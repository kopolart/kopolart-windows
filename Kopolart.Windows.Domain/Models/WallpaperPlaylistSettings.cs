using System;
using System.Collections.Generic;

namespace Kopolart.Windows.Domain.Models
{
    public class WallpaperPlaylistSettings
    {
        public bool IsEnabled { get; set; } = false;
        public WallpaperRotationInterval Interval { get; set; } = WallpaperRotationInterval.Daily;
        public bool Shuffle { get; set; } = false;
        public WallpaperPlacement Placement { get; set; } = WallpaperPlacement.Fill;
        public string MonitorId { get; set; } = string.Empty;
        public int CurrentIndex { get; set; } = -1;
        public DateTime? LastRotatedUtc { get; set; }
        public List<WallpaperPlaylistEntry> Entries { get; set; } = new();
    }
}
