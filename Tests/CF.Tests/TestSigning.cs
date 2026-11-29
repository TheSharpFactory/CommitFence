using System.Security.Cryptography;

namespace CF.Tests;

/// <summary>
/// The key the test releases are signed with, as the release workflow signs the real ones (ECDSA P-256, SHA-256, DER).
/// </summary>
internal static class TestSigning
{
    private static readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public static string PublicKey
    {
        get { return _key.ExportSubjectPublicKeyInfoPem(); }
    }

    public static byte[] Sign(byte[] data)
    {
        return _key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    }
}