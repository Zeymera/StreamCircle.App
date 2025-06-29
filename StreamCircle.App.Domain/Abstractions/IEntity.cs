namespace StreamCircle.App.Domain.Abstractions;

public interface IEntity<T>
{
    T Key { get; set; }
}
