namespace Kopolart.Windows.Domain.Models
{
    public class UpdateInfo
    {
        public string Version { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Sha256 { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string ReleaseNotes { get; set; } = string.Empty;
        public System.Collections.Generic.List<UpdateReleaseItem> Updates { get; set; } = new();

        /// <summary>
        /// Strips optional leading 'v' and any SemVer pre-release ('-') or build metadata ('+')
        /// suffix before parsing with <see cref="System.Version"/>.
        /// </summary>
        public static bool TryNormalizeVersion(string? raw, out System.Version version)
        {
            version = new System.Version(0, 0);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var cleaned = CleanVersionString(raw);
            if (cleaned.StartsWith("v", System.StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned[1..];
            }

            int dashIndex = cleaned.IndexOf('-');
            if (dashIndex >= 0)
            {
                cleaned = cleaned[..dashIndex];
            }

            return System.Version.TryParse(cleaned, out version!);
        }

        /// <summary>
        /// Strips build metadata ('+commitSha') from a version string for clean UI display.
        /// </summary>
        public static string CleanVersionString(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var trimmed = raw.Trim();
            int plusIndex = trimmed.IndexOf('+');
            return plusIndex >= 0 ? trimmed[..plusIndex] : trimmed;
        }

        /// <summary>
        /// True when this update's version is newer than the given current version.
        /// Single home for the comparison that was previously copy-pasted at every
        /// call site; returns false when either version fails to parse.
        /// </summary>
        public bool IsNewerThan(string currentVersion)
        {
            if (string.IsNullOrWhiteSpace(Version))
            {
                return false;
            }

            if (!TryNormalizeVersion(Version, out var remote) ||
                !TryNormalizeVersion(currentVersion, out var local))
            {
                return false;
            }

            return remote > local;
        }
    }
}
