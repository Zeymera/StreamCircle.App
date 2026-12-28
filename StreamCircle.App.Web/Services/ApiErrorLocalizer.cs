using System.Globalization;
using Microsoft.Extensions.Localization;
using StreamCircle.App.Web.Extensions;
using StreamCircle.App.Web.Resources;

namespace StreamCircle.App.Web.Services;

internal interface IApiErrorLocalizer
{
    string Localize(ApiError error);
}

internal sealed class ApiErrorLocalizer(IStringLocalizer<SharedResource> localizer) : IApiErrorLocalizer
{
    public string Localize(ApiError error)
    {
        var key = localizer[$"ApiError_{error.Code}"];
        if (key.ResourceNotFound)
            return string.IsNullOrWhiteSpace(error.Description) ? error.Code : error.Description;

        var @params = error.Params ?? new Dictionary<string, string>();
        return error.Code switch
        {
            // The generic text alone doesn't say which field failed — show the specific messages
            // from the API (e.g. "Description must be at most 2000 characters.").
            "validation_failed" when error.ValidationErrors is { Count: > 0 } errors
                => string.Join(' ', errors.Values.SelectMany(m => m).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct()),

            "file_too_large" when @params.TryGetValue("maxBytes", out var maxBytesStr)
                                   && long.TryParse(maxBytesStr, out var maxBytes)
                => string.Format(CultureInfo.CurrentCulture, key.Value, FormatBytes(maxBytes)),

            "unsupported_file_type" when @params.TryGetValue("mime", out var mime)
                                          && @params.TryGetValue("supported", out var supported)
                => string.Format(CultureInfo.CurrentCulture, key.Value, mime, supported),

            _ => key.Value,
        };
    }

    private static string FormatBytes(long bytes)
    {
        const long mb = 1024 * 1024;
        const long gb = mb * 1024;
        return bytes >= gb
            ? $"{bytes / (double)gb:0.##} GB"
            : $"{bytes / (double)mb:0.#} MB";
    }
}
