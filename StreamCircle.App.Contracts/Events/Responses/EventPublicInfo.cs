namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventPublicInfo(
    Guid     Id,
    string   Name,
    string   EventHeader,
    DateTime DateTime,
    string?  Address,
    string?  CoverImageUrl,
    string   CreatorLangCode);
