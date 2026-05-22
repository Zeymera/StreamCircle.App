using QRCoder;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class QrCodeGeneratorService : IQrCodeGeneratorService
{
    public string GenerateQrCode(string content, int width = 300, int height = 300, string? darkHex = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData  = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        using var qrCode      = new PngByteQRCode(qrCodeData);

        var qrCodeImage = darkHex is not null
            ? qrCode.GetGraphic(20, ParseHexRgba(darkHex), [255, 255, 255, 255])
            : qrCode.GetGraphic(20);

        if (qrCodeImage is null || qrCodeImage.Length == 0)
            throw new InvalidOperationException("Failed to generate QR code image.");

        return Convert.ToBase64String(qrCodeImage);
    }

    private static byte[] ParseHexRgba(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 6)
        {
            return [
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16),
                255
            ];
        }
        return [0, 0, 0, 255];
    }
}
