using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StreamCircle.App.Application;
using StreamCircle.App.Domain;
using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Attributes;
using System;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Json;
using System.Threading;

namespace StreamCircle.App.Infrastructure.Interceptors;
public sealed class AuditInterceptor(
    ICurrentUserService CurrentUserService,
    Collection<EntityAuditMap> AuditMap) : SaveChangesInterceptor
{
    private static readonly List<Type> _auditTypes = GetAuditEntities();
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context is null)
        {
            return base.SavedChanges(eventData, result);
        }

        if (eventData.Context is AppDbContext context)
        {
            if (CreateAuditEntry(context).GetAwaiter().GetResult())
            {
                context.SaveChanges();
            }
        }
        return base.SavedChanges(eventData, result);
    }
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context is null)
        {
            return base.SavingChanges(eventData, result);
        }
        AddAuditLogs((AppDbContext)eventData.Context).GetAwaiter().GetResult();

        return base.SavingChanges(eventData, result);
    }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
    InterceptionResult<int> result,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context is null)
        {
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
        AddAuditLogs((AppDbContext)eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context is null)
        {
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }
        if (eventData.Context is AppDbContext context)
        {
            if (CreateAuditEntry(context).GetAwaiter().GetResult())
            {
                context.SaveChangesAsync(cancellationToken);
            }
        }
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }
    private Task<bool> CreateAuditEntry(AppDbContext context)
    {
        if (AuditMap.Count > 0)
        {
            bool isAdded = false;
            foreach (var auditMap in AuditMap)
            {
                var key = auditMap.Entry.Metadata.FindPrimaryKey();
                if (key is null) continue;
                var entityKeyValue = key.Properties.Select(p => auditMap.Entry.Property(p.Name).CurrentValue).FirstOrDefault();
                if (entityKeyValue is null) continue;
                var audit = Activator.CreateInstance(auditMap.AuditInfo.Type, [entityKeyValue, auditMap.AuditInfo.Action, auditMap.AuditInfo.UserId, auditMap.AuditInfo.Properties]);
                if (audit is not null)
                {
                    context.Add(audit);
                    isAdded = true;
                }
            }
            if (isAdded)
            {
                return Task.FromResult(true);
            }
            AuditMap.Clear();
        }
        return Task.FromResult(false);
    }

    private static char GetAction(EntityState state) => state switch
    {
        EntityState.Added => 'I',
        EntityState.Modified => 'M',
        EntityState.Deleted => 'D',
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };
#pragma warning disable IDE0305 // Simplify collection initialization
    private static List<Type> GetAuditEntities() => AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract && t.BaseType is not null &&t.BaseType.IsGenericType && t.BaseType.GetGenericTypeDefinition() == typeof(Audit<>))
            .ToList();
#pragma warning restore IDE0305 // Simplify collection initialization
    private static string AuditString(EntityState state, object? oldValue, object? newValue) =>
     state switch
     {
         EntityState.Added => $"{newValue}",
         EntityState.Modified => $"{(oldValue is null ? "" : oldValue)} => {newValue}",
         EntityState.Deleted => $"{oldValue}",
         _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
     };
    private Task AddAuditLogs(AppDbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries()
                     .Where(e => e.State == EntityState.Added ||
                                 e.State == EntityState.Modified ||
                                 e.State == EntityState.Deleted))
        {
            SetUpdateFields(entry, CurrentUserService.UserId);
            if (entry.Entity is not IAuditEntity)
            {
                continue;
            }
            var auditEntityInfo = entry.Entity.GetType().GetCustomAttribute<AuditEntityNameAttribute>();
            if (auditEntityInfo is null) continue;
            var auditEntity = _auditTypes.FirstOrDefault(t => t.Name == auditEntityInfo.Name)??throw new InvalidOperationException($"Audit entity type '{auditEntityInfo.Name}' not found.");
            var action = GetAction(entry.State);
            var properties = entry.Entity.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => !Attribute.IsDefined(p, typeof(AuditIgnoreAttribute)))
                 .ToArray();
            List<PropertyMap> propertyObjs = [];
            foreach (var property in properties)
            {
                var oldValue = entry.OriginalValues[property.Name];
                var newValue = entry.CurrentValues[property.Name];
                var auditStr = AuditString(entry.State, oldValue, newValue);
                propertyObjs.Add(new(property.Name, auditStr));
            }
            var jsonValue = JsonSerializer.Serialize(propertyObjs);
            var auditInfo = new AuditInfo(auditEntity, action, CurrentUserService.UserId, jsonValue);
            AuditMap.Add(new EntityAuditMap(entry, auditInfo));
        }
        return Task.CompletedTask;
    }
    private static void SetUpdateFields(EntityEntry entry, int UserId)
    {
        if (entry.Entity is not IAuditEntity entity)
        {
            return;
        }
        if (entry.State == EntityState.Added)
        {
            entity.CreatedBy = UserId;
            entity.CreatedAt = DateTime.UtcNow;
        }
        entity.UpdatedBy = UserId;
        entity.UpdatedAt = DateTime.UtcNow;
    }
    private sealed record PropertyMap(string Name, string Value);
}
public sealed record EntityAuditMap(EntityEntry Entry, AuditInfo AuditInfo);
public sealed record AuditInfo(Type Type, char Action, int UserId, string Properties);
