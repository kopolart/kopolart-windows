using System;

namespace Kopolart.Windows.Domain.Models
{
    public class WallpaperPlaylistEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
