using System.Text.RegularExpressions;

namespace StreamCircle.App.Gateway;

// Drops common bot-scan paths (WordPress, phpMyAdmin, .env probes, etc.) at the
// edge so they never reach YARP's forwarder. Returns 404 with no body and logs
// at Debug only to keep production logs clean.
internal static partial class BotPathFilter
{
    [GeneratedRegex(
        @"^/(?:wp-(?:admin|login|content|includes|json)|xmlrpc\.php|\.env|\.git|\.aws|\.ssh|phpmyadmin|pma|dbadmin|myadmin|sqladmin|administrator|wordpress|drupal|joomla|magento|typo3|vendor|backup|actuator|cgi-bin|owa|autodiscover|webdav)(?:/|$|\.)",
        RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    public static IApplicationBuilder UseBotPathFilter(this IApplicationBuilder app)
    {
        return app.Use(async (ctx, next) =>
        {
            var path = ctx.Request.Path.Value;
            if (!string.IsNullOrEmpty(path) && Pattern().IsMatch(path))
            {
                var logger = ctx.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("BotPathFilter");
                logger.LogDebug("Blocked bot-scan path {Path} from {Ip}.",
                    path, ctx.Connection.RemoteIpAddress);

                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            await next();
        });
    }
}
