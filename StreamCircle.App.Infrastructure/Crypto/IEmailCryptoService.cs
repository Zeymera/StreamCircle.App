namespace StreamCircle.App.Infrastructure.Abstractions;

public interface IEmailCryptoService
{
    byte[] Encrypt(string email);
    string Decrypt(byte[] encrypted);
    string Hash(string email);
}
