namespace StreamCircle.App.Web.Services;

internal static class TimeConversationService
{
    public static DateTime ToLocal(DateTime utc, string timeZoneId)
    {
        if (utc.Kind != DateTimeKind.Utc)
        {
            utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        }
        var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return TimeZoneInfo.ConvertTimeToUtc(utc, tz);
    }
}
