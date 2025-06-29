namespace StreamCircle.App.Domain.Attributes;
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class AuditIgnoreAttribute : Attribute
{
}