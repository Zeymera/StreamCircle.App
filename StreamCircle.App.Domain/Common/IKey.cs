namespace StreamCircle.App.Domain.Common;

public interface IKey<T>
{
    T Id { get; }
}
