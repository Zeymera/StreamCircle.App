using System.Security.Cryptography;

namespace StreamCircle.App.SharedService.SecurityService;

public static class Protection
{
    private const string _goldenKey = "dmVyeSFjb21wbGV4QEtleSEhc2hvdWxkXmNvbWVIZXI=";

    private static byte[] GetKey() => Convert.FromBase64String(_goldenKey);

    public static string Protect(string value)
    {
        byte[] encrypted;
        using var aesAlg = Aes.Create();
        aesAlg.Key = GetKey();
        aesAlg.GenerateIV(); // Use a randomly generated IV for each encryption
        var iv = aesAlg.IV; // Store the IV for decryption
        var encryptor = aesAlg.CreateEncryptor(); // Use default IV handling to avoid CA5401
        using var msEncrypt = new MemoryStream();
        msEncrypt.Write(iv, 0, iv.Length); // Prepend the IV to the encrypted data
        using var csEncrypt = new CryptoStream(msEncrypt, encryptor, CryptoStreamMode.Write);
        using (var swEncrypt = new StreamWriter(csEncrypt))
            swEncrypt.Write(value);
        encrypted = msEncrypt.ToArray();
        return Convert.ToBase64String(encrypted);
    }

    public static string Unprotect(string value)
    {
        string plaintext;
        using var aesAlg = Aes.Create();
        aesAlg.Key = GetKey();
        byte[] cipherText = Convert.FromBase64String(value);
        byte[] iv = new byte[aesAlg.BlockSize / 8];
        Array.Copy(cipherText, 0, iv, 0, iv.Length); // Extract the IV from the encrypted data
        aesAlg.IV = iv;
        var decryptor = aesAlg.CreateDecryptor(); // Use default IV handling to avoid CA5401
        using var msDecrypt = new MemoryStream(cipherText, iv.Length, cipherText.Length - iv.Length);
        using var csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Read);
        using var srDecrypt = new StreamReader(csDecrypt);
        plaintext = srDecrypt.ReadToEnd();
        return plaintext;
    }

    public static string GenerateApiKey()
    {
        var key = new byte[64];
        using (var generator = RandomNumberGenerator.Create())
            generator.GetBytes(key);
        return Convert.ToBase64String(key);
    }
}
