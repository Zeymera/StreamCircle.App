using System.Diagnostics.CodeAnalysis;

namespace StreamCircle.App.Infrastructure;

public static class CrossAuditRegistry
{

    private static readonly Dictionary<Type, Rule> _rules = [];
    internal static void Register(Type entityType, Rule rule) =>
        _rules[entityType] = rule;
    public static bool TryGet(Type entityType, [NotNullWhen(true)] out Rule? rule) =>
        _rules.TryGetValue(entityType, out rule);
}
