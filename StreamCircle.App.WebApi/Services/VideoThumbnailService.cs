using System.ComponentModel;
using System.Diagnostics;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

/// <summary>
/// Grabs a single frame from a video with ffmpeg. The input is an HTTP(S) URL, so ffmpeg seeks with
/// range requests and only reads a few MB even for very large files.
/// </summary>
internal sealed class VideoThumbnailService(ILogger<VideoThumbnailService> logger) : IVideoThumbnailService
{
    private const int MaxDimension = 400;
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(90);

    public async Task<MemoryStream?> GenerateAsync(Uri sourceUrl, CancellationToken ct)
    {
        // 1 s in avoids the black first frame many videos start with; very short clips fall back to 0 s.
        foreach (var seconds in new[] { "1", "0" })
        {
            var jpeg = await TryExtractAsync(sourceUrl, seconds, ct);
            if (jpeg is not null) return jpeg;
        }
        return null;
    }

    private async Task<MemoryStream?> TryExtractAsync(Uri sourceUrl, string seekSeconds, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("ffmpeg")
        {
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
        };

        // ArgumentList (no shell) — the presigned URL is never interpolated into a command string,
        // and it is never logged because it carries a signature.
        foreach (var arg in new[]
        {
            "-hide_banner", "-loglevel", "error", "-nostdin",
            "-protocol_whitelist", "http,https,tcp,tls,crypto",
            "-ss", seekSeconds,
            "-i", sourceUrl.AbsoluteUri,
            "-frames:v", "1",
            "-vf", $"scale={MaxDimension}:{MaxDimension}:force_original_aspect_ratio=decrease",
            // mjpeg wants full-range yuvj420p; most videos are limited-range yuv420p, which the encoder rejects.
            "-pix_fmt", "yuvj420p",
            "-c:v", "mjpeg", "-q:v", "4",
            "-f", "image2pipe", "pipe:1",
        })
            psi.ArgumentList.Add(arg);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);

        Process? process = null;
        try
        {
            process = Process.Start(psi);
            if (process is null) return null;

            // Drain stderr concurrently so a chatty ffmpeg can't block on a full pipe.
            var stderrTask = process.StandardError.ReadToEndAsync(cts.Token);
            var output = new MemoryStream();
            await process.StandardOutput.BaseStream.CopyToAsync(output, cts.Token);
            await process.WaitForExitAsync(cts.Token);
            var stderr = await stderrTask;

            if (process.ExitCode != 0 || output.Length == 0)
            {
                logger.LogWarning("[VideoThumbnail] ffmpeg produced no frame (seek={Seek}s, exit={Exit}): {Stderr}",
                    seekSeconds, process.ExitCode, Truncate(stderr));
                await output.DisposeAsync();
                return null;
            }

            output.Position = 0;
            logger.LogInformation("[VideoThumbnail] Extracted frame at {Seek}s ({Bytes} bytes).", seekSeconds, output.Length);
            return output;
        }
        catch (Win32Exception ex)
        {
            // ffmpeg is installed in the Docker image; locally it may simply be missing.
            logger.LogWarning(ex, "[VideoThumbnail] ffmpeg not found on PATH — video thumbnails are skipped.");
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("[VideoThumbnail] ffmpeg timed out after {Timeout}s.", _timeout.TotalSeconds);
            return null;
        }
        finally
        {
            if (process is { HasExited: false })
            {
                try { process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { /* already exited */ }
            }
            process?.Dispose();
        }
    }

    private static string Truncate(string s) => s.Length <= 500 ? s.Trim() : s[..500].Trim();
}
