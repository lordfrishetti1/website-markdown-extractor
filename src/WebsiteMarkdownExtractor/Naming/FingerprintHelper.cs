using System;
using System.Security.Cryptography;
using System.Text;

namespace WebsiteMarkdownExtractor.Naming;

/// <summary>
/// Computes cryptographic fingerprints for content identity and change detection.
/// </summary>
public static class FingerprintHelper
{
    /// <summary>
    /// Computes a deterministic SHA-256 fingerprint of the given bytes.
    /// </summary>
    /// <param name="data">The byte data to fingerprint.</param>
    /// <returns>8-character hex string (first 32 bits of SHA-256).</returns>
    public static string ComputeShortFingerprint(byte[] data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));

        using (var sha256 = SHA256.Create())
        {
            var hash = sha256.ComputeHash(data);
            // Return first 4 bytes (8 hex digits)
            return Convert.ToHexString(hash, 0, 4);
        }
    }

    /// <summary>
    /// Computes a full SHA-256 fingerprint of the given bytes as a 64-character hex string.
    /// </summary>
    /// <param name="data">The byte data to fingerprint.</param>
    /// <returns>64-character hex string (complete SHA-256).</returns>
    public static string ComputeFullFingerprint(byte[] data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));

        using (var sha256 = SHA256.Create())
        {
            var hash = sha256.ComputeHash(data);
            return Convert.ToHexString(hash);
        }
    }

    /// <summary>
    /// Computes a full SHA-256 fingerprint of the given UTF-8 string.
    /// </summary>
    /// <param name="text">The text to fingerprint.</param>
    /// <returns>64-character hex string (complete SHA-256).</returns>
    public static string ComputeFullFingerprint(string text)
    {
        if (text == null) throw new ArgumentNullException(nameof(text));
        return ComputeFullFingerprint(Encoding.UTF8.GetBytes(text));
    }
}
