using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using System.Diagnostics;

namespace StreamCircle.App.MigrationService;

#pragma warning disable CA1515 // Consider making public types internal
public class MigrationWorker(IServiceProvider serviceProvider,
#pragma warning restore CA1515 // Consider making public types internal
    IHostApplicationLifetime hostApplicationLifetime) : BackgroundService
{
    public const string ActivitySourceName = "Migrations";
    private static readonly ActivitySource s_activitySource = new(ActivitySourceName);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var activity = s_activitySource.StartActivity("Migrating database", ActivityKind.Client);

        try
        {
            using var scope = serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await RunMigrationAsync(dbContext, stoppingToken);
            await SeedDataAsync(dbContext, stoppingToken);
        }
        catch
        {
            throw;
        }
        hostApplicationLifetime.StopApplication();
    }

    private static async Task RunMigrationAsync(AppDbContext dbContext, CancellationToken cancellationToken)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        });
    }
    private static async Task SeedDataAsync(AppDbContext dbContext, CancellationToken cancellationToken)
    {

        User adminUser = new("admin@streamcircle.com", "System", "Admin");
        adminUser.SetPassword("Admin1234!");
        adminUser.EmailConfirmedSet();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await dbContext.UserSet.AddAsync(adminUser, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

}
