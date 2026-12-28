using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace Microsoft.Extensions.Hosting;

public static class FileLoggingExtensions
{
    private const long   MaxFileSizeBytes   = 100L * 1024 * 1024; // 100 MB
    private const int    RetainedFileCount  = 5;
    private const string OutputTemplate     =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    /// <summary>
    /// Adds a rolling file sink that writes to the configured log directory.
    /// Reads log path from Logging:FilePath config or LOGGING_FILEPATH env var (defaults to /logs).
    /// Rotates daily and on 100 MB file size limit. Keeps last 5 files. No-op when log directory does not exist
    /// (local dev without the volume mounted).
    /// </summary>
#pragma warning disable CA1303 // Do not pass literals as localized parameters - this is diagnostic/debug output
    public static IHostApplicationBuilder AddFileLogging(
        this IHostApplicationBuilder builder, string serviceName)
    {
        var logBasePath = builder.Configuration["Logging:FilePath"]
            ?? Environment.GetEnvironmentVariable("LOGGING_FILEPATH")
            ?? "/logs";

        var logDir = Path.Combine(logBasePath, serviceName);

        Console.WriteLine("[FileLogging] Service: " + serviceName);
        Console.WriteLine("[FileLogging] Base log path: " + logBasePath);
        Console.WriteLine("[FileLogging] Full log directory: " + logDir);
        Console.WriteLine("[FileLogging] Base path exists: " + Directory.Exists(logBasePath));

        // Skip silently in local dev when the volume is not mounted or inaccessible
        try
        {
            if (!Directory.Exists(logBasePath))
            {
                Console.WriteLine("[FileLogging] Base path does not exist, skipping file logging");
                return builder;
            }

            Directory.CreateDirectory(logDir);
            Console.WriteLine("[FileLogging] Directory created/verified: " + logDir);
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.WriteLine("[FileLogging] ERROR - Permission denied: " + ex.Message);
            return builder;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[FileLogging] ERROR - " + ex.GetType().Name + ": " + ex.Message);
            return builder;
        }

        var filePath = Path.Combine(logDir, serviceName + "-.log");

        Console.WriteLine("[FileLogging] Log file path: " + filePath);
        Console.WriteLine("[FileLogging] Max file size: " + (MaxFileSizeBytes / 1024 / 1024) + " MB");
        Console.WriteLine("[FileLogging] Retained files: " + RetainedFileCount);

        var serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Is(builder.Environment.IsDevelopment()
                ? LogEventLevel.Debug
                : LogEventLevel.Information)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System",    LogEventLevel.Warning)
            // Polly logs 2 Information lines per outbound HttpClient call (every health probe).
            // Retries and failures are still logged — they are Warning or above.
            .MinimumLevel.Override("Polly",     LogEventLevel.Warning)
            .WriteTo.File(
                path:                    filePath,
                rollingInterval:         RollingInterval.Day,
                fileSizeLimitBytes:      MaxFileSizeBytes,
                retainedFileCountLimit:  RetainedFileCount,
                rollOnFileSizeLimit:     true,
                outputTemplate:          OutputTemplate,
                formatProvider:          System.Globalization.CultureInfo.InvariantCulture,
                shared:                  false)
            .CreateLogger();

        Console.WriteLine("[FileLogging] Serilog configured for service: " + serviceName);
        builder.Logging.AddSerilog(serilogLogger, dispose: true);
        Console.WriteLine("[FileLogging] File logging enabled successfully for: " + serviceName);
        return builder;
    }
#pragma warning restore CA1303
}
