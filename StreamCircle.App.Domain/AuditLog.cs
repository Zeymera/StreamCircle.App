
using StreamCircle.App.Domain.Abstractions;
using System.Diagnostics.CodeAnalysis;

namespace StreamCircle.App.Domain;

public sealed class AuditLog : IEntity<Guid>
{
    public Guid Id { get; private set; }
    public string EntityName { get; private set; }
    public string? TableName { get; private set; }
    public string Action { get; private set; }
    public DateTime Timestamp { get; private set; }
    public int UserId { get; private set; }
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public string? ChangedColumns { get; private set; }

    public string? PrimaryKeyValue { get; set; }
    private AuditLog(
        Guid Id,
        string EntityName,
        string? TableName,
        string Action,
        DateTime Timestamp,
        int UserId,
        string? PrimaryKeyValue)
    {
        this.Id = Id;
        this.EntityName = EntityName;
        this.TableName = TableName;
        this.Action = Action;
        this.Timestamp = Timestamp;
        this.UserId = UserId;
        this.PrimaryKeyValue = PrimaryKeyValue;
    }

    public static AuditLog CreateAudit(
        string EntityName,
        string? TableName,
        string Action,
        int UserId,
        string? PrimaryKeyValue) => new(
            Guid.CreateVersion7(),
            EntityName,
            TableName,
            Action,
            DateTime.UtcNow,
            UserId,
            PrimaryKeyValue
            );

    public static void New([NotNull] AuditLog AuditLog, string NewValues) => AuditLog.NewValues = NewValues;
    public static void Delete([NotNull] AuditLog AuditLog, string OldValues) => AuditLog.OldValues = OldValues;
    public static void Update([NotNull] AuditLog AuditLog, string OldValues, string NewValues, string ChangeColumns)
    {
        AuditLog.OldValues = OldValues;
        AuditLog.NewValues = NewValues;
        AuditLog.ChangedColumns = ChangeColumns;
    }
}
