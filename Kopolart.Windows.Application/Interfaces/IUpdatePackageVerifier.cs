namespace Kopolart.Windows.Application.Interfaces
{
    /// <summary>
    /// Validates downloaded update packages before the launcher swaps and executes them.
    /// </summary>
    public interface IUpdatePackageVerifier
    {
        /// <summary>
        /// Returns true when the file passes integrity (optional SHA-256) and Authenticode/metadata checks.
        /// </summary>
        bool ValidatePackage(string filePath, string? expectedSha256 = null);
    }
}
