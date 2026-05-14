namespace StreamCircle.App.Infrastructure;

public sealed record Rule(
       Type TargetLogType,
       Func<object, string> ExtractTargetKey,
       string ActionPrefix);
