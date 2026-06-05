namespace StreamCircle.App.Web.Models;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1515")]
public sealed class RegisterFormModel
{
    public string FirstName     { get; set; } = "";
    public string LastName      { get; set; } = "";
    public string Email         { get; set; } = "";
    public string Password      { get; set; } = "";
    public string LangCode      { get; set; } = "en";
    public string TimeZoneId { get; set; } = "";
    public bool   TermsAccepted { get; set; }
}
