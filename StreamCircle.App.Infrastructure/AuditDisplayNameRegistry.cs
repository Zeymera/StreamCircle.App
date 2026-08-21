using System.Text.RegularExpressions;

namespace StreamCircle.App.Infrastructure;

public static class AuditDisplayNameRegistry
{
    private static readonly Dictionary<(Type EntityType, string propertyName), string> _map = [];
    private static readonly Dictionary<(Type EntityType, string propertyName), string> _mapIgnore = [];
    private static readonly Dictionary<(Type EntityType, string propertyName), Func<object?, object?>> _mapMask = [];

    internal static void Register(Type entityType, string propertyName, string displayName)
        => _map[(entityType, propertyName)] = displayName;

    internal static void IgnoreRegister(Type entityType, string propertyName)
        => _mapIgnore[(entityType, propertyName)] = propertyName;

    internal static void MaskRegister(Type entityType, string propertyName, Func<object?, object?> mask)
        => _mapMask[(entityType, propertyName)] = mask;

    public static string Resolve(Type entityType, string propertyName)
        => _map.TryGetValue((entityType, propertyName), out var auditProperty)
            ? auditProperty
            : SplitPascalCase(propertyName);


    public static bool ResolveIgnore(Type entityType, string propertyName) => _mapIgnore.ContainsKey((entityType, propertyName));

    // Applied at snapshot-build time — value going into the audit JSON, never the live entity.
    public static object? ApplyMask(Type entityType, string propertyName, object? value)
        => _mapMask.TryGetValue((entityType, propertyName), out var mask) ? mask(value) : value;

    private static string SplitPascalCase(string name)
        => Regex.Replace(name, "(?<=[a-z])([A-Z])|(?<=[A-Z])([A-Z][a-z])", " $1$2").Trim();
}
