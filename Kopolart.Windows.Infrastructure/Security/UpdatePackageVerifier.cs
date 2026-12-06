using Kopolart.Windows.Application.Interfaces;
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

namespace Kopolart.Windows.Infrastructure.Security
{
    public sealed class UpdatePackageVerifier : IUpdatePackageVerifier
    {
        // Single-file bundle is normally > 15MB; anything under 1MB is corrupt or an error page
        private const long MinimumPackageSizeBytes = 1024 * 1024;

        public bool ValidatePackage(string filePath, string? expectedSha256 = null)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return false;

            var fileInfo = new FileInfo(filePath);
            if (fileInfo.Length < MinimumPackageSizeBytes)
            {
                Debug.WriteLine($"Update validation failed: downloaded file size ({fileInfo.Length} bytes) is too small");
                return false;
            }

            try
            {
                if (!string.IsNullOrWhiteSpace(expectedSha256))
                {
                    using var stream = File.OpenRead(filePath);
                    var actualHash = Convert.ToHexString(SHA256.HashData(stream));
                    if (!string.Equals(actualHash, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.WriteLine($"Update validation failed: SHA-256 mismatch for {filePath}");
                        return false;
                    }
                }

                var versionInfo = FileVersionInfo.GetVersionInfo(filePath);
                bool matchesCompanyOrProduct =
                    string.Equals(versionInfo.ProductName, "Kopolart", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(versionInfo.CompanyName, "Kopolart", StringComparison.OrdinalIgnoreCase);

                if (!matchesCompanyOrProduct)
                {
                    Debug.WriteLine($"Update validation failed: unexpected product/company ({versionInfo.ProductName} / {versionInfo.CompanyName})");
                    return false;
                }

                // When the running binary is signed, require a valid signature from the exact same signer.
                var currentExe = Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrEmpty(currentExe) && AuthenticodeVerifier.IsSigned(currentExe))
                {
                    if (!AuthenticodeVerifier.HasValidAuthenticodeSignature(filePath))
                    {
                        Debug.WriteLine($"Update validation failed: Authenticode signature verification failed for {filePath}");
                        return false;
                    }

                    var currentThumbprint = AuthenticodeVerifier.GetSignerThumbprint(currentExe);
                    var newThumbprint = AuthenticodeVerifier.GetSignerThumbprint(filePath);
                    if (string.IsNullOrWhiteSpace(currentThumbprint) ||
                        !string.Equals(currentThumbprint, newThumbprint, StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.WriteLine($"Update validation failed: signer thumbprint mismatch for {filePath}");
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Update validation encountered an error for {filePath}: {ex}");
                return false;
            }
        }
    }
}
