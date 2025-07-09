namespace StreamCircle.App.Application.Abstractions;

public interface IQrCodeGeneratorService
{
    public string GenerateQrCode(string content, int width = 300, int height = 300);
}
