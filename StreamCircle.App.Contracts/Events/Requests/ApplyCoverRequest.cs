namespace StreamCircle.App.Contracts.Events.Requests;

public sealed record ApplyCoverRequest(Guid CacheKey, int Index);
