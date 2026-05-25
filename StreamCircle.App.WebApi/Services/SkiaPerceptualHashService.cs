using SkiaSharp;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

// ─────────────────────────────────────────────────────────────────────────────
// IMAGE DUPLICATE DETECTION — how it works end-to-end
// ─────────────────────────────────────────────────────────────────────────────
//
// Goal: detect when a guest uploads the same photo twice (or two guests upload
// the same photo from a shared WhatsApp / screenshot) WITHOUT relying on the
// raw bytes being identical. Compression, format conversion, and minor edits
// all change the bytes but leave a perceptually identical image.
//
// Approach: 64-bit DCT-based perceptual hash (pHash). Compared with Hamming
// distance (number of differing bits). Industry standard for this use case;
// no external service or AI model required.
//
// Algorithm (this file):
//   1. Decode the image and resize to 32×32, converting to grayscale via
//      Rec. 601 luma (matches what pHash libraries produce). Resizing kills
//      high-frequency detail so cropped/recompressed copies still match.
//   2. Apply a 2-D Discrete Cosine Transform — energy concentrates into the
//      top-left low-frequency coefficients (same idea JPEG uses).
//   3. Keep only the top-left 8×8 block of DCT coefficients (64 numbers).
//      Skip the [0,0] DC coefficient because it captures overall brightness
//      and would dominate the hash.
//   4. Compute the median of the remaining 63 coefficients, then emit one
//      bit per cell of the 8×8 block: 1 if coefficient > median, else 0.
//   5. Pack the 64 bits into a long — that's the perceptual hash.
//
// Comparison (in IPerceptualHashService.HammingDistance):
//   distance = popcount(a XOR b)   — single CPU instruction, free to scale
//
// Thresholds (used in StreamEndpointBuilder.FindDuplicateAsync):
//     0–2 bits → byte-near-identical (re-save of same JPEG)
//     3–5 bits → same image, recompressed/converted (WhatsApp, format swap)
//     6–10    → similar but distinct (next frame of same scene)
//     10+     → unrelated images
//   We use ≤ 5 — published sweet spot: catches recompression while staying
//   off false positives between sibling photos.
//
// Storage + flow:
//   • StreamCircleItem.Phash (long?) — the hash
//   • StreamCircleItem.DuplicateOfFileId (Guid?) — points at the earlier
//     "original" upload in the same event when this one is a duplicate
//   • Computed in ThumbnailService's R2-buffered pass so we only read the
//     image once. After the hash is known, the job scans existing per-event
//     hashes (index: EventId, Phash) and writes the result via
//     ExecuteUpdateAsync — no entity materialisation needed.
//   • Idempotent and silent: we don't reject the upload or notify the user;
//     the data flag is there for the gallery UI to dedupe / group later.
// ─────────────────────────────────────────────────────────────────────────────
internal sealed class SkiaPerceptualHashService(ILogger<SkiaPerceptualHashService> logger) : IPerceptualHashService
{
    private const int Size      = 32;
    private const int HashBlock = 8;
    private static readonly double[][] _dctMatrix = BuildDctMatrix(Size);

    public long? Compute(Stream imageStream)
    {
        try
        {
            using var bitmap = SKBitmap.Decode(imageStream);
            if (bitmap is null) return null;

            var pixels = ResizeToGrayscale(bitmap);
            var dct    = ApplyDct(pixels);

            var coeffs = new double[HashBlock * HashBlock];
            int idx = 0;
            for (int y = 0; y < HashBlock; y++)
                for (int x = 0; x < HashBlock; x++)
                    coeffs[idx++] = dct[y][x];

            var sorted = coeffs.Skip(1).OrderBy(v => v).ToArray();
            var median = sorted[sorted.Length / 2];

            ulong hash = 0UL;
            for (int i = 0; i < 64; i++)
                if (coeffs[i] > median) hash |= 1UL << i;

            return unchecked((long)hash);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "pHash computation failed.");
            return null;
        }
    }

    private static double[][] ResizeToGrayscale(SKBitmap src)
    {
        using var resized = src.Resize(new SKImageInfo(Size, Size), SKSamplingOptions.Default);
        var values = NewMatrix(Size);
        if (resized is null) return values;

        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var c = resized.GetPixel(x, y);
                // Rec. 601 luma — matches what most pHash libraries use.
                values[y][x] = 0.299 * c.Red + 0.587 * c.Green + 0.114 * c.Blue;
            }
        return values;
    }

    private static double[][] ApplyDct(double[][] pixels)
    {
        // Two 1-D DCTs via matrix multiplication: T · pixels · Tᵀ
        var temp = NewMatrix(Size);
        for (int i = 0; i < Size; i++)
            for (int j = 0; j < Size; j++)
            {
                double sum = 0;
                for (int k = 0; k < Size; k++)
                    sum += _dctMatrix[i][k] * pixels[k][j];
                temp[i][j] = sum;
            }

        var result = NewMatrix(Size);
        for (int i = 0; i < Size; i++)
            for (int j = 0; j < Size; j++)
            {
                double sum = 0;
                for (int k = 0; k < Size; k++)
                    sum += temp[i][k] * _dctMatrix[j][k];
                result[i][j] = sum;
            }
        return result;
    }

    private static double[][] BuildDctMatrix(int n)
    {
        var m = NewMatrix(n);
        var c0 = Math.Sqrt(1.0 / n);
        var c  = Math.Sqrt(2.0 / n);
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                m[i][j] = (i == 0 ? c0 : c) * Math.Cos((2 * j + 1) * i * Math.PI / (2.0 * n));
        return m;
    }

    private static double[][] NewMatrix(int n)
    {
        var m = new double[n][];
        for (int i = 0; i < n; i++) m[i] = new double[n];
        return m;
    }
}
