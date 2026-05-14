using StreamCircle.App.Contracts.Auths.Requests;
using StreamCircle.App.Contracts.Auths.Responses;

namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IAuthenticationService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task LogoutAsync(CancellationToken cancellationToken = default);
    Task<PasswordChangeResponse> PasswordChange(PasswordChangeRequest passwordChangeRequest, CancellationToken cancellationToken = default);
}
