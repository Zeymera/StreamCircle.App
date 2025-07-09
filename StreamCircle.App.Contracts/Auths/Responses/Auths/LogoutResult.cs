namespace StreamCircle.App.Contracts.Auths.Responses.Auths;

public sealed record LogoutResult(bool IsSuccess,
    string? Message);