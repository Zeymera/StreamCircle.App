
namespace StreamCircle.App.AppHost.DbConnectionString;

internal abstract record ConnectionString(DbSetting Setting, string Provider)
{
    public abstract string GetConnectionString();
}
