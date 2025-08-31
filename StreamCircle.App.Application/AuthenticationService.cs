using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Contracts.Auths.Requests.Auths;
using StreamCircle.App.Contracts.Auths.Responses.Auths;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.SharedService;

namespace StreamCircle.App.Application;

public sealed class AuthenticationService(IUserService userService, IJwtTokenService tokenService) : IAuthenticationService
{
    public async Task<ApiResponse<LoginResult>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userService.GetUserByEmailAsync(request.EmailAddress, cancellationToken);
        if (user is null) return new ApiResponse<LoginResult>().Failure("User could not be found", 404, "NotFound");
        if (!user.EmailConfirmed) return new ApiResponse<LoginResult>().Failure("Email not confirmed", 403, "Forbidden");
        if (user.LockoutEnabled) return new ApiResponse<LoginResult>().Failure("User is lockout", 403, "Forbidden");
        if (!user.VerifyPassword(request.Password)) return new ApiResponse<LoginResult>().Failure("Invalid password or email address", 401, "Unauthorized");
        var accessToken = tokenService.CreateToken(user);
        var refreshToken = tokenService.GetRefreshToken();
        await userService.SaveUserTokenAsync(user.Key, accessToken, [.. refreshToken], cancellationToken);
        //return new ApiResponse<LoginResult>().SuccessResult(new LoginResult(accessToken, Convert.ToBase64String(refreshToken)));
        return new ApiResponse<LoginResult>().SuccessResult(new LoginResult("FirstName", "LastName", "en-Us", "AccessToken", "RefreshToken"));
    }
    public Task<ApiResponse<LogoutResult>> LogoutAsync(CancellationToken cancellationToken = default) =>
        // Implementation for logout
        throw new NotImplementedException();
    public Task<ApiResponse<PasswordChangeResult>> PasswordChange(PasswordChangeRequest passwordChangeRequest, CancellationToken cancellationToken = default) => throw new NotImplementedException();

    public async Task<ApiResponse<RefreshResult>> RefreshTokenAsync(RefreshRequest refreshRequest, CancellationToken cancellationToken = default)
    {
        if (!StringService.IsBase64String(refreshRequest.RefreshToken))
        {
            throw new ArgumentException("Invalid refresh token format", nameof(refreshRequest));
        }
        var refreshTokenByteArray = Convert.FromBase64String(refreshRequest.RefreshToken);
        var userToken = await userService.GetUserTokenAsync(refreshRequest.UserId, refreshTokenByteArray);
        if (userToken is null)
        {
            return new ApiResponse<RefreshResult>().Failure("Invalid refresh token", 401, "Unauthorized");
        }
        var user = await userService.GetByKeyAsync(refreshRequest.UserId, cancellationToken);
        if (user is null)
            return new ApiResponse<RefreshResult>().Failure("Invalid user Id", 401, "NotFound");
        var accessToken = tokenService.CreateToken(user);
        var refreshToken = tokenService.GetRefreshToken();
        await userService.SaveUserTokenAsync(user.Key, accessToken, [.. refreshToken], cancellationToken);
        return new ApiResponse<RefreshResult>().SuccessResult(new RefreshResult(accessToken, Convert.ToBase64String(refreshToken)));
    }
}
