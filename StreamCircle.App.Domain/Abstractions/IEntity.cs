namespace StreamCircle.App.Domain.Abstractions;

public interface IEntity<T>
{
    T Id { get; }
}
