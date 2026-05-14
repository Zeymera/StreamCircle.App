using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class UserCompany(Guid userId, string name, ICollection<byte>? image = null)
     : NonAuditableEntity<int>
{
    public Guid UserId { get; private set; } = userId;
    public string? Name { get; private set; } = name;
    public ICollection<byte>? Image { get; private set; } = image;
}
