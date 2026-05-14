using QRCoder;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class QrCodeGeneratorService : IQrCodeGeneratorService
{
    public string GenerateQrCode(string content, int width = 300, int height = 300)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Content cannot be null or empty.", nameof(content));
        }
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        byte[] qrCodeImage = qrCode.GetGraphic(20);
        if (qrCodeImage is null || qrCodeImage.Length == 0)
        {
            throw new InvalidOperationException("Failed to generate QR code image.");
        }
        return Convert.ToBase64String(qrCodeImage);
    }
}
