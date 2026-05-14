namespace StreamCircle.App.Domain.Users;

public readonly record struct UserId(int Value)
{
    public static readonly UserId Empty = new(0);
    public bool IsEmpty => Value == 0;

}
