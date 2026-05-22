namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IQrCodeGeneratorService
{
    /// <param name="darkHex">Optional hex color for the dark modules, e.g. "004ac6". Defaults to black.</param>
    string GenerateQrCode(string content, int width = 300, int height = 300, string? darkHex = null);
}
