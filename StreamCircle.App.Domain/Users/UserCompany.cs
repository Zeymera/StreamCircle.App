namespace StreamCircle.App.Domain.Users;

public sealed class UserCompany(
  Guid userId,
  string name,
  ICollection<byte>? image = null)
     : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; private set; } = userId;
    public string? Name { get; private set; } = name;
    public ICollection<byte>? Image { get; private set; } = image;
}
