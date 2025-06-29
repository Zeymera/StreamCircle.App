namespace StreamCircle.App.Domain.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class AuditEntityNameAttribute : Attribute
{
    public string Name { get; }

    public AuditEntityNameAttribute(string name)
    {
        ArgumentNullException.ThrowIfNull(name, nameof(name));
        Name = name;
    }
}

