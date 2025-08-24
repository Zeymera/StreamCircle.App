using StreamCircle.App.Configuration;

namespace StreamCircle.App.AppHost.AppHost.DbConnectionString;

internal sealed record NpgsqlConnectionString(
    DbSetting Setting
    ) : ConnectionString(Setting, "Postgres")
{
    public override string GetConnectionString()
    {
        var baseConnectionString = $"Host={Setting.DataSource};Port={Setting.Port};Database={Setting.Database};Username={Setting.UserName};Password={Setting.Password}";
        if (!string.IsNullOrEmpty(Setting.Additions))
        {
            baseConnectionString += Setting.Additions;
        }
        return baseConnectionString;
    }
}