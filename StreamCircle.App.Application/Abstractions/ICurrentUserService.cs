namespace StreamCircle.App.Application.Abstractions;

public interface ICurrentUserService
{
    Guid UserId { get; }
    string EmailAddress { get; }
}
