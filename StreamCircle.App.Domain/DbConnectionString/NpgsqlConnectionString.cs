using StreamCircle.App.Domain.AppSettings;

namespace StreamCircle.App.Domain.DbConnectionString;

public sealed record NpgsqlConnectionString(
    DbSettings Setting
    ) : ConnectionString(Setting, "Postgres")
{
    public override string GetConnectionString()
    {
        var baseConnectionString = $"Host={Setting.DataSource};Port=${Setting.Port};Database={Setting.DataSource};Username={Setting.UserName};Password={Setting.Password}";
        if (!string.IsNullOrEmpty(Setting.Additions))
        {
            baseConnectionString += Setting.Additions;
        }
        return baseConnectionString;
    }
}