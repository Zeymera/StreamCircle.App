using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using StreamCircle.App.Web.Services;

namespace StreamCircle.App.Web.Pages;

/// <summary>
/// Base class for all pages that require an authenticated user.
/// Guarantees UserStateService is populated before OnPageInitializedAsync runs,
/// eliminating the race condition between MainLayout and the page both trying
/// to initialize UserStateService concurrently.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "<Pending>")]
public abstract class AuthenticatedPageBase : ComponentBase
{
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private UserStateService UserState { get; set; } = default!;

    protected AuthenticationState Auth { get; private set; } = default!;

    protected string? UserTimeZoneId => UserState.TimeZoneId;

    private TimeZoneInfo? _userTz;
    private TimeZoneInfo UserTz => _userTz ??= ResolveTimeZone(UserTimeZoneId);

    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch { return TimeZoneInfo.Utc; }
    }

    protected DateTime ToUserLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), UserTz);

    protected string FormatDate(DateTime utc, string format = "dd MMM yyyy") =>
        ToUserLocal(utc).ToString(format, CultureInfo.CurrentCulture);

    protected string FormatDate(DateTime? utc, string format = "dd MMM yyyy") =>
        utc.HasValue ? FormatDate(utc.Value, format) : "";

    protected override sealed async Task OnInitializedAsync()
    {
        Auth = await AuthStateProvider.GetAuthenticationStateAsync();
        UserState.Initialize(Auth.User);
        await OnPageInitializedAsync();
    }

    protected virtual Task OnPageInitializedAsync() => Task.CompletedTask;
}
