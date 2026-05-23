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
    public static IHostApplicationBuilder AddFileLogging(
        this IHostApplicationBuilder builder, string serviceName)
    {
        var logBasePath = builder.Configuration["Logging:FilePath"]
            ?? Environment.GetEnvironmentVariable("LOGGING_FILEPATH")
            ?? "/logs";

        var logDir = Path.Combine(logBasePath, serviceName);

        // Skip silently in local dev when the volume is not mounted or inaccessible
        try
        {
            if (!Directory.Exists(logBasePath))
                return builder;

            Directory.CreateDirectory(logDir);
        }
        catch (UnauthorizedAccessException)
        {
            // Skip silently if we don't have permission to create the directory
            return builder;
        }

        var filePath = Path.Combine(logDir, $"{serviceName}-.log");

        var serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Is(builder.Environment.IsDevelopment()
                ? LogEventLevel.Debug
                : LogEventLevel.Information)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System",    LogEventLevel.Warning)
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

        builder.Logging.AddSerilog(serilogLogger, dispose: true);
        return builder;
    }
}
