namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IQrCodeGeneratorService
{
    public string GenerateQrCode(string content, int width = 300, int height = 300);
}
