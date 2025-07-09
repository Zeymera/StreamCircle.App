using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Domain;
using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Attributes;
using System.Reflection;
using System.Text.Json;

namespace StreamCircle.App.Infrastructure.Interceptors;
public sealed class AuditInterceptor(ICurrentUserService CurrentUserService) : SaveChangesInterceptor
{
    private static readonly List<Type> _auditTypes = GetAuditEntities();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context is null)
        {
            return base.SavingChanges(eventData, result);
        }
        if (eventData.Context is not AppDbContext context)
        {
            return base.SavingChanges(eventData, result);
        }
        var auditWrapper = GetAuditWrapper(context, CurrentUserService.UserId);
        AddAuditEntriesToContext((AppDbContext)eventData.Context, auditWrapper);
        return base.SavingChanges(eventData, result);
    }
    public async override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
    InterceptionResult<int> result,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context is null)
        {
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        if (eventData.Context is not AppDbContext context)
        {
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
        var auditWrapper = GetAuditWrapper(context, CurrentUserService.UserId);
        await AddAuditEntriesToContext((AppDbContext)eventData.Context, auditWrapper);
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
    private static List<AuditWrapper> GetAuditWrapper(AppDbContext context, Guid userId)
    {
        var auditWrappers = new List<AuditWrapper>();
        foreach (var entityEntry in context.ChangeTracker.Entries()
                     .Where(e => e.State == EntityState.Added ||
                                 e.State == EntityState.Modified ||
                                 e.State == EntityState.Deleted))
        {
            SetUpdateFields(entityEntry, userId);
            if (entityEntry.Entity is not IAuditableEntity)
            {
                continue;
            }
            var auditEntityInfo = entityEntry.Entity.GetType().GetCustomAttribute<AuditEntityNameAttribute>();
            if (auditEntityInfo is null) continue;
            var auditEntity = _auditTypes.FirstOrDefault(t => t.Name == auditEntityInfo.Name)??throw new InvalidOperationException($"Audit entity type '{auditEntityInfo.Name}' not found.");
            auditWrappers.Add(new(entityEntry, auditEntity));
        }
        return auditWrappers;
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
            .Where(t => t.IsClass && !t.IsAbstract && t.BaseType is not null && t.BaseType == typeof(Audit))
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
    private Task AddAuditEntriesToContext(AppDbContext context, List<AuditWrapper> auditWrappers)
    {
        foreach (var auditWrapper in auditWrappers)
        {
            var action = GetAction(auditWrapper.Entry.State);
            var properties = auditWrapper.Entry.Entity.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => !Attribute.IsDefined(p, typeof(AuditIgnoreAttribute)))
                 .ToArray();
            List<PropertyMap> propertyChanges = [];
            foreach (var property in properties)
            {
                var oldValue = auditWrapper.Entry.OriginalValues[property.Name];
                var newValue = auditWrapper.Entry.CurrentValues[property.Name];
                var auditStr = AuditString(auditWrapper.Entry.State, oldValue, newValue);
                propertyChanges.Add(new(property.Name, auditStr));
            }
            var jsonValue = JsonSerializer.Serialize(propertyChanges);
            var audit = Activator.CreateInstance(auditWrapper.Audit, [action, CurrentUserService.UserId, jsonValue]);
            if (audit is not null)
            {
                context.Add(audit);
            }
        }
        return Task.CompletedTask;
    }
    private static void SetUpdateFields(EntityEntry entry, Guid userId)
    {
        if (entry.Entity is not IAuditableEntity entity)
        {
            return;
        }
        if (entry.State == EntityState.Added)
        {
            entity.CreatedBy = userId;
            entity.CreatedAt = DateTime.UtcNow;
        }
        entity.UpdatedBy = userId;
        entity.UpdatedAt = DateTime.UtcNow;
    }
    private sealed record PropertyMap(string Name, string Value);
    private sealed record AuditWrapper(EntityEntry Entry, Type Audit);
}
