using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Maldact.Backend.Server;

/// <summary>Creates the server's TLS certificate.</summary>
public static class CertificateManager
{
    /// <summary>Creates a new self-signed certificate.</summary>
    /// <param name="commonName">Common name of the certificate's subject.</param>
    /// <param name="expirationDays">Number of days the certificate is valid.</param>
    /// <returns>The certificate with its private key. Dispose it after use.</returns>
    public static X509Certificate2 GetCertificate(string commonName = "MaldactServer", int expirationDays = 7)
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest($"CN={commonName}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        
        using var transientCert = req.CreateSelfSigned(DateTimeOffset.Now, DateTimeOffset.Now.AddDays(expirationDays));
        
        // a certificate from CreateSelfSigned can't always be used for TLS directly, so export and reload it
        var ephemeralPassword = Guid.NewGuid().ToString("N");
        
        byte[] pfxBytes = transientCert.Export(X509ContentType.Pfx, ephemeralPassword);
        return new X509Certificate2(pfxBytes, ephemeralPassword);
    }
}