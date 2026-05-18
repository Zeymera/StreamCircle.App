using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.WebUtilities;
using System.Xml.Linq;

namespace StreamCircle.App.Web.Services;

/// <summary>
/// Provides a single fixed Data Protection key from the DataProtection:Key env var.
/// Returns a fresh XElement on every call — XmlKeyManager mutates returned elements.
/// Generate the key: openssl rand -base64 64 | tr -d '\n'
/// On Windows PowerShell: [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(64))
/// </summary>
internal sealed class FixedKeyXmlRepository(string masterKeyBase64) : IXmlRepository
{
    private readonly string _base64Url =
        WebEncoders.Base64UrlEncode(Convert.FromBase64String(masterKeyBase64));

    // Re-parse on every call — XmlKeyManager mutates the returned XElement objects.
    // The outer <descriptor deserializerType="..."> must have exactly ONE child (the inner
    // <descriptor>) because ImportFromXml calls element.Elements().Single() internally.
    public IReadOnlyCollection<XElement> GetAllElements() =>
    [
        XElement.Parse(
            "<key id=\"a3f8b1c2-d4e5-6f70-8901-a2b3c4d5e6f7\" version=\"1\">" +
            "<creationDate>2024-01-01T00:00:00.0000000Z</creationDate>" +
            "<activationDate>2024-01-01T00:00:00.0000000Z</activationDate>" +
            "<expirationDate>2124-01-01T00:00:00.0000000Z</expirationDate>" +
            "<descriptor deserializerType=\"Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel.AuthenticatedEncryptorDescriptorDeserializer, Microsoft.AspNetCore.DataProtection\">" +
            "<descriptor>" +
            "<encryption algorithm=\"AES_256_CBC\" />" +
            "<validation algorithm=\"HMACSHA256\" />" +
            $"<masterKey><value>{_base64Url}</value></masterKey>" +
            "</descriptor>" +
            "</descriptor>" +
            "</key>")
    ];

    public void StoreElement(XElement element, string friendlyName) { }
}
