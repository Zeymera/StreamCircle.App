using StreamCircle.App.Domain.AppSettings;

namespace StreamCircle.App.Domain.DbConnectionString;

public abstract record ConnectionString(DbSettings Setting, string Provider)
{
    public abstract string GetConnectionString();
}
