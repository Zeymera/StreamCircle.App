using Microsoft.AspNetCore.DataProtection.Repositories;
using System.Xml.Linq;

namespace StreamCircle.App.Web.Services;

/// <summary>
/// Provides a single fixed Data Protection key derived from the DataProtection:Key environment
/// variable. The same key on every instance/restart — no database or file-system dependency.
/// Generate the key once: openssl rand -base64 64 | tr -d '\n'
/// </summary>
internal sealed class FixedKeyXmlRepository(string masterKeyBase64) : IXmlRepository
{
    private readonly IReadOnlyCollection<XElement> _keys =
    [
        XElement.Parse($"""
            <key id="a3f8b1c2-d4e5-6f70-8901-a2b3c4d5e6f7" version="1">
              <creationDate>2024-01-01T00:00:00.0000000Z</creationDate>
              <activationDate>2024-01-01T00:00:00.0000000Z</activationDate>
              <expirationDate>2124-01-01T00:00:00.0000000Z</expirationDate>
              <descriptor deserializerType="Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel.AuthenticatedEncryptorDescriptorDeserializer, Microsoft.AspNetCore.DataProtection">
                <encryption algorithm="AES_256_CBC" />
                <validation algorithm="HMACSHA256" />
                <masterKey><value>{masterKeyBase64}</value></masterKey>
              </descriptor>
            </key>
            """)
    ];

    public IReadOnlyCollection<XElement> GetAllElements() => _keys;

    public void StoreElement(XElement element, string friendlyName) { } // key is fixed
}
