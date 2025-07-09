using System.Runtime.InteropServices;

namespace StreamCircle.App.SharedService;
public sealed class OSService
{
    public static bool IsWindows() =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    public static bool IsMacOS() =>
        RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

    public static bool IsLinux() =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Linux);

    public static string FileSeperator
    {
        get
        {
            if (IsWindows()) return "\\";
            if (IsMacOS()) return "/";
            if (IsLinux()) return "/";
            return "\\";
        }
    }
}
