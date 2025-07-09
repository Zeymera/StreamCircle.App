using System.Text.RegularExpressions;

namespace StreamCircle.App.SharedService;

public static partial class RegexService
{
    public static bool IsEmail(string value)
    {
        Regex regex = EmailRegex();
        Match match = regex.Match(value);
        if (match.Success)
            return true;
        return false;
    }

    [GeneratedRegex(@"^([\w\.\-]+)@([\w\-]+)((\.(\w){2,3})+)$")]
    private static partial Regex EmailRegex();
}
