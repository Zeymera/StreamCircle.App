namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record AiCoverOptionsResponse(string CacheKey, IReadOnlyList<string> Options);
