using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StreamCircle.App.Application;
using StreamCircle.App.Domain;
using StreamCircle.App.Domain.Abstractions;
using System.Text.Json;

namespace StreamCircle.App.Infrastructure;
public sealed class AuditSaveChangesInterceptor(ICurrentUserService CurrentUserService) : SaveChangesInterceptor
{

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context is null)
        {
            return base.SavingChanges(eventData, result);
        }
        AddAuditLogs(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    private void AddAuditLogs(DbContext context)
    {
        var auditEntries = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries()
                     .Where(e => e.State == EntityState.Added ||
                                 e.State == EntityState.Modified ||
                                 e.State == EntityState.Deleted))
        {
            if (entry.Entity is AuditLog) continue; // Don't audit the audit table

            var audit = AuditLog.CreateAudit(
                entry.Entity.GetType().Name,
                entry.Metadata.GetTableName(),
                entry.State.ToString(),
                CurrentUserService.UserId,
                JsonSerializer.Serialize(
                    entry.Properties
                         .Where(p => p.Metadata.IsPrimaryKey())
                         .ToDictionary(p => p.Metadata.Name, p => p.CurrentValue)
                ));
            if (entry.State == EntityState.Added)
            {
                AuditLog.New(audit, JsonSerializer.Serialize(entry.CurrentValues.ToObject()));
            }
            else if (entry.State == EntityState.Deleted)
            {


                AuditLog.Delete(audit, JsonSerializer.Serialize(entry.CurrentValues.ToObject()));
            }
            else if (entry.State == EntityState.Modified)
            {
                var changedColumns = entry.Properties
                    .Where(p => p.IsModified)
                    .Select(p => p.Metadata.Name)
                    .ToList();
                AuditLog.Update(audit, JsonSerializer.Serialize(entry.CurrentValues.ToObject()), JsonSerializer.Serialize(entry.CurrentValues.ToObject())
                    , JsonSerializer.Serialize(changedColumns));
            }
            SetUpdateFields(entry, CurrentUserService.UserId);
            auditEntries.Add(audit);
        }
        context.AddRange(auditEntries);
    }

    private static void SetUpdateFields(EntityEntry entity, int UserId)
    {
        if (entity.Entity is not IAuditEntity auditEntity)
        {
            return;
        }
        if (entity.State == EntityState.Added)
        {

            auditEntity.CreatedBy = UserId;
            auditEntity.CreatedAt = DateTime.UtcNow;
        }
        else
        {
            auditEntity.UpdatedBy = UserId;
            auditEntity.UpdatedAt = DateTime.UtcNow;
        }

    }
}
