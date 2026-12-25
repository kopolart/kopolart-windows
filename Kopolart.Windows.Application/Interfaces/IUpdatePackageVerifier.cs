namespace Kopolart.Windows.Application.Interfaces
{
    /// <summary>
    /// Validates downloaded update packages before the launcher swaps and executes them.
    /// </summary>
    public interface IUpdatePackageVerifier
    {
        /// <summary>
        /// Returns true when the file passes size, metadata, and Authenticode (when signed) checks.
        /// </summary>
        bool ValidatePackage(string filePath);
    }
}
