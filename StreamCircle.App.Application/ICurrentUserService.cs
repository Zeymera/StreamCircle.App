namespace StreamCircle.App.Application;

public interface ICurrentUserService
{
    int UserId { get; }
    string EmailAddress { get; }
}