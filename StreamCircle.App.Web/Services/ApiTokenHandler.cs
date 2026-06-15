using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.JSInterop;
using StreamCircle.App.Contracts.Auths.Requests;
using StreamCircle.App.Contracts.Auths.Responses;
using StreamCircle.App.Web.Extensions;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;

namespace StreamCircle.App.Web.Services;

// Scoped — one per Blazor circuit.
// Never calls GetAuthenticationStateAsync directly; reads tokens from UserStateService
// which is populated by MainLayout (a component — the correct place per MS docs).
internal sealed class ApiTokenHandler(
    IHttpContextAccessor httpContextAccessor,
    UserStateService userState,
    IHttpClientFactory clientFactory,
    TimeProvider time,
    IJSRuntime jsRuntime,
    ILogger<ApiTokenHandler> logger) : HttpMessageHandler
{
    private static readonly TimeSpan _refreshThreshold = TimeSpan.FromMinutes(2);
    private static readonly JwtSecurityTokenHandler _jwtHandler = new();

    private string? _jwt;
    private string? _refreshToken;
    private bool    _loaded;
    private bool    _refreshFailed;

    // ── HttpMessageHandler ────────────────────────────────────────────────────
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var jwt = await GetJwtAsync(ct);

        // HttpClient.SendAsync marks the request as "already sent" before invoking the
        // handler pipeline. Passing the same object to a second HttpClient (api-transport)
        // would throw "The request message was already sent. Cannot send the same request
        // message multiple times." — so we clone it into a fresh HttpRequestMessage.
        using var forwarded = Clone(request);
        if (jwt is not null)
            forwarded.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        // Forward the original host/scheme so the API can build URLs that point back to
        // the actual domain the user is on (streamcircle.app / streamcircle.nl / anindapaylas.tr).
        // Without this, the API would see "webapi:8080" as the host on internal calls.
        // Skip when the caller already set these headers (e.g. AuthApiClient passes them
        // explicitly from NavigationManager.BaseUri because HttpContext isn't reliable in
        // Blazor InteractiveServer circuit mode). Adding again would produce duplicate
        // comma-joined values like "streamcircle.app, webapp:8080".
        var ctx = httpContextAccessor.HttpContext;
        if (ctx is not null
            && ctx.Request.Host.HasValue
            && !forwarded.Headers.Contains("X-Original-Host"))
        {
            forwarded.Headers.TryAddWithoutValidation("X-Original-Host",   ctx.Request.Host.ToString());
            forwarded.Headers.TryAddWithoutValidation("X-Original-Scheme", ctx.Request.Scheme);
        }

        // "api-transport" is registered with AddHttpClient, so Aspire's service-discovery
        // handler resolves https+http://webapi → real endpoint automatically.
        var response = await clientFactory.CreateClient("api-transport").SendAsync(forwarded, ct);

        // On 401: the JWT may have just expired between the pre-flight check and the actual
        // API call. Try refreshing and retrying the request once before signing out.
        // Skip if a refresh already failed this cycle (_refreshFailed) or there is no refresh token.
        if (response.StatusCode == HttpStatusCode.Unauthorized
            && !_refreshFailed
            && !string.IsNullOrEmpty(_refreshToken))
        {
            logger.LogDebug("API returned 401 — attempting token refresh before signing out.");
            var newJwt = await TryRefreshAsync(_refreshToken, ct);

            if (newJwt is not null)
            {
                logger.LogDebug("Token refreshed after 401 — retrying request.");
                response.Dispose();
                using var retry = Clone(request);
                retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", newJwt);
                if (ctx is not null
                    && ctx.Request.Host.HasValue
                    && !retry.Headers.Contains("X-Original-Host"))
                {
                    retry.Headers.TryAddWithoutValidation("X-Original-Host",   ctx.Request.Host.ToString());
                    retry.Headers.TryAddWithoutValidation("X-Original-Scheme", ctx.Request.Scheme);
                }
                response = await clientFactory.CreateClient("api-transport").SendAsync(retry, ct);
            }
            else
            {
                _refreshFailed = true;
            }
        }

        // If still 401 (refresh failed or retry also rejected), the session is genuinely invalid.
        // Sign out to clear the stale cookie AND push the user to /login so they don't sit on a
        // half-broken page. NavigationManager.NavigateTo would throw NavigationException, which
        // typed API clients silently swallow with `catch { return null; }` — so we use
        // window.location.assign via IJSRuntime instead. That triggers a real browser navigation
        // which also discards the now-stale cookie cleanly.
        // Guard: in SSR / prerender the JS connection isn't established yet; in that case fall back
        // to ctx.Response.Redirect when HttpContext is available and the response hasn't started.
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            logger.LogWarning("API returned 401 after refresh attempt — session invalid, redirecting to /login.");

            if (ctx is not null && !ctx.Response.HasStarted)
            {
                await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                ctx.Response.Redirect("/login");
            }
            else
            {
                // Circuit mode (or response already streaming): use a client-side redirect.
                // Best-effort: JS may be unavailable in edge cases (no active circuit).
                try
                {
                    await jsRuntime.InvokeVoidAsync("location.assign", ct, "/login");
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "Client-side redirect to /login failed; cookie will be cleared on next full navigation.");
                }
            }
        }

        return response;
    }

    // WHY WE CLONE THE REQUEST
    //
    // HttpClient.SendAsync has a built-in guard against reusing the same HttpRequestMessage
    // object. Internally it does:
    //
    //   if (Interlocked.Exchange(ref request._sendStatus, MessageAlreadySent) == MessageAlreadySent)
    //       throw new InvalidOperationException("The request message was already sent...");
    //
    // This flag is set on the HttpRequestMessage *before* the handler pipeline is invoked.
    // By the time our ApiTokenHandler.SendAsync receives the request, _sendStatus is already
    // MessageAlreadySent. If we pass the same object to the transport client's SendAsync,
    // that second HttpClient performs the same check and throws.
    //
    // The fix is to create a fresh HttpRequestMessage (with _sendStatus = 0 = never sent)
    // that carries the same method, URI, headers, content, and options. The content is
    // shared by reference (not deep-copied) which is safe because buffered payloads
    // (JsonContent, StringContent, MultipartFormDataContent) have not been consumed yet —
    // the outer HttpClient only sets the flag; it never reads the body stream itself.
    private static HttpRequestMessage Clone(HttpRequestMessage src)
    {
        var dst = new HttpRequestMessage(src.Method, src.RequestUri)
        {
            Content       = src.Content,   // shared reference — body not yet consumed
            Version       = src.Version,
            VersionPolicy = src.VersionPolicy,
        };
        foreach (var (k, v) in src.Headers)
            dst.Headers.TryAddWithoutValidation(k, v);
        foreach (var (k, v) in src.Options)
            dst.Options.Set(new HttpRequestOptionsKey<object?>(k), v);
        return dst;
    }

    // ── Token acquisition ─────────────────────────────────────────────────────
    private async Task<string?> GetJwtAsync(CancellationToken ct)
    {
        EnsureLoaded();

        if (string.IsNullOrEmpty(_jwt))
            return null;

        if (!_refreshFailed && IsNearExpiry(_jwt))
        {
            if (string.IsNullOrEmpty(_refreshToken))
            {
                logger.LogDebug("JWT near expiry but no refresh token — clearing.");
                _jwt = null;
                return null;
            }

            logger.LogDebug("JWT near expiry — attempting refresh.");
            var newJwt = await TryRefreshAsync(_refreshToken, ct);
            if (newJwt is not null)
            {
                logger.LogDebug("Token refresh succeeded.");
                _jwt = newJwt;
            }
            else
            {
                logger.LogDebug("Token refresh failed — clearing to prevent retry loop.");
                _refreshFailed = true;
                _jwt           = null;
                return null;
            }
        }

        return _jwt;
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        // SSR / pre-render: HttpContext is available; use it directly.
        // GetAuthenticationStateAsync must NOT be called here — the circuit isn't established yet.
        var ctx = httpContextAccessor.HttpContext;
        if (ctx is not null)
        {
            if (ctx.User?.Identity?.IsAuthenticated == true)
            {
                _jwt          = ctx.User.FindFirst("jwt")?.Value;
                _refreshToken = ctx.User.FindFirst("refresh_token")?.Value;
                logger.LogDebug("Tokens loaded from HttpContext.");
            }
            else
            {
                logger.LogDebug("HttpContext present but user not authenticated.");
            }
            return;
        }

        // Circuit mode: read from UserStateService.
        // UserStateService was populated by MainLayout.OnInitializedAsync which called
        // GetAuthenticationStateAsync from within a component — the correct place per MS docs.
        _jwt          = userState.Jwt;
        _refreshToken = userState.RefreshToken;

        if (_jwt is not null)
            logger.LogDebug("Tokens loaded from UserStateService.");
        else
            logger.LogDebug("No tokens in UserStateService — user not authenticated or layout not yet initialised.");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private bool IsNearExpiry(string jwt)
    {
        try
        {
            var token = _jwtHandler.ReadJwtToken(jwt);
            return token.ValidTo - time.GetUtcNow().UtcDateTime <= _refreshThreshold;
        }
        catch { return true; }
    }

    private async Task<string?> TryRefreshAsync(string refreshToken, CancellationToken ct)
    {
        try
        {
            var client   = clientFactory.CreateClient("refresh");
            var response = await client.PostAsJsonAsync(
                "/api/auth/refresh", new RefreshRequest(refreshToken), ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogDebug("Refresh failed — endpoint returned non-success.");
                return null;
            }

            var (result, _) = await response.ReadApiResponseAsync<LoginResponse>(ct);
            if (result is null) return null;

            _jwt          = result.Token;
            _refreshToken = result.RefreshToken;
            userState.Update(result.Token, result.RefreshToken);

            var ctx = httpContextAccessor.HttpContext;
            if (ctx is not null)
                await TryUpdateCookieAsync(ctx, result);
            else
                logger.LogDebug("Cookie not updated (circuit mode) — token cached in-memory.");

            return result.Token;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Token refresh threw an exception.");
            return null;
        }
    }

    private static async Task TryUpdateCookieAsync(HttpContext ctx, LoginResponse result)
    {
        try
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, result.EmailAddress),
                new("display_name",  result.DisplayName),
                new("jwt",           result.Token),
                new("refresh_token", result.RefreshToken),
            };
            var identity  = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await ctx.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc   = DateTimeOffset.UtcNow.AddDays(7),
                });
        }
        catch { /* best-effort */ }
    }
}
