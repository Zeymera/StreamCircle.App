using StreamCircle.App.Contracts.Auths.Requests.Auths;
using StreamCircle.App.Contracts.Auths.Responses.Auths;
using StreamCircle.App.Contracts.Common;

namespace StreamCircle.App.Application.Abstractions;
public interface IAuthenticationService
{
    Task<ApiResponse<LoginResult>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<LogoutResult>> LogoutAsync(CancellationToken cancellationToken = default);
    Task<ApiResponse<RefreshResult>> RefreshTokenAsync(RefreshRequest refreshRequest, CancellationToken cancellationToken = default);
    Task<ApiResponse<PasswordChangeResult>> PasswordChange(PasswordChangeRequest passwordChangeRequest, CancellationToken cancellationToken = default);
}
