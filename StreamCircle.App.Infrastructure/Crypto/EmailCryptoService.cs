using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;

namespace StreamCircle.App.Infrastructure.Abstractions;

public class EmailCryptoService(IConfiguration config) : IEmailCryptoService
{    
    private readonly byte[] _encryptionKey = Convert.FromBase64String(config["Crypto:EmailEncryptionKey"]!);  // 32 byte, AES-256
    private readonly byte[] _hmacKey = Convert.FromBase64String(config["Crypto:EmailHmacKey"]!);        // 32 byte, HMAC key!
    public byte[] Encrypt(string email)
    {
        // AES-256-GCM: her encrypt'te random nonce, authenticated encryption
        var nonce = new byte[12];
        RandomNumberGenerator.Fill(nonce);

        var plaintext = Encoding.UTF8.GetBytes(email.ToLowerInvariant().Trim());
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_encryptionKey, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        // [nonce (12)] + [tag (16)] + [ciphertext]
        return [.. nonce, .. tag, .. ciphertext];
    }

    public string Decrypt(byte[] encrypted)
    {
        // Rows that haven't been backfilled yet store an empty placeholder — treat as "no email".
        if (encrypted.Length == 0) return string.Empty;

        var nonce = encrypted[..12];
        var tag = encrypted[12..28];
        var ciphertext = encrypted[28..];
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(_encryptionKey, 16);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return Encoding.UTF8.GetString(plaintext);
    }

    public string Hash(string email)
    {
        var data = Encoding.UTF8.GetBytes(email.ToLowerInvariant().Trim());
        using var hmac = new HMACSHA256(_hmacKey);
        return Convert.ToHexString(hmac.ComputeHash(data)).ToLowerInvariant();
    }
}