using StreamCircle.App.Configuration;

namespace StreamCircle.App.AppHost.AppHost.DbConnectionString;

internal static class ConnectionStringFactory
{
    private const string _postgress = "Postgres";

    public static string CreateConnectionString(DbSetting dbSetting) =>
        dbSetting is null
            ? throw new ArgumentNullException(nameof(dbSetting))
            : dbSetting.Provider switch
            {
                _postgress => new NpgsqlConnectionString(dbSetting).GetConnectionString(),
                _ => throw new NotSupportedException($"Provider {dbSetting.Provider} is not supported."),
            };
}
