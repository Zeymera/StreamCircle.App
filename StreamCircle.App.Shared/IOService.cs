using System.Reflection;

namespace StreamCircle.App.SharedService;
public static class IOService
{
    public static string BaseDirectory { get; private set; } = Path.GetDirectoryName(Assembly.GetEntryAssembly()!.Location)!;
    public static string MapPath(string path)
    {
        ;
        path = path.Replace("~/", "", StringComparison.InvariantCultureIgnoreCase).TrimStart('/');
        return Path.Combine(BaseDirectory, path);
    }
    private static string GetPath(string filePathAndName) => filePathAndName.Replace(@"\", OSService.FileSeperator, StringComparison.InvariantCultureIgnoreCase);
    public async static Task<string> ReadAllTextAsync(string filePathAndName)
    {
        var path = GetPath(filePathAndName);
        return await File.ReadAllTextAsync(path);
    }


    public static string ReadAllText(string filePathAndName)
    {
        var path = GetPath(filePathAndName);
        return File.ReadAllText(path);
    }

}

