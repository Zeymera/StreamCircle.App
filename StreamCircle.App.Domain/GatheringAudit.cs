
namespace StreamCircle.App.Domain;

public sealed class GatheringAudit(char Action, int UserId, string Values) : Audit(nameof(Gathering), Action, UserId, Values)
{
}