using StreamCircle.App.Domain.AppSettings;

namespace StreamCircle.App.Domain.DbConnectionString;

public static class ConnectionStringFactory
{
    private const string _postgre = "Postgress";

    public static string CreateConnectionString(DbSettings dbSetting) =>
        dbSetting is null
            ? throw new ArgumentNullException(nameof(dbSetting))
            : dbSetting.Provider switch
            {
                _postgre => new NpgsqlConnectionString(dbSetting).GetConnectionString(),
                _ => throw new NotSupportedException($"Provider {dbSetting.Provider} is not supported."),
            };
}
