namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventPublicInfo(
    Guid     Id,
    string   Name,
    string   EventHeader,
    DateTime DateTime,
    string?  Address,
    Uri?     CoverImageUrl,
    string   CreatorLangCode,
    bool     IsAcceptingUploads,
    bool     IsPaid);
