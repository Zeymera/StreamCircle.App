using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StreamCircle.App.Infrastructure.Abstractions;

namespace StreamCircle.App.Infrastructure.Convertors;

public class EmailCryptoConvertor(IEmailCryptoService crypto) : ValueConverter<string, byte[]>(
        v => crypto.Encrypt(v),
        v => crypto.Decrypt(v))
{
}