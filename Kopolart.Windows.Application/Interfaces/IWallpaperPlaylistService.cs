using Kopolart.Windows.Domain.Models;

namespace Kopolart.Windows.Application.Interfaces
{
    public interface IWallpaperPlaylistService
    {
        WallpaperPlaylistSettings GetSettings();
        void UpdateSettings(WallpaperPlaylistSettings settings);
        bool AddEntry(string fileName, string filePath);
        bool RemoveEntry(string idOrPath);
        bool ContainsPath(string filePath);
        void ClearEntries();
        WallpaperSetResult RotateNext(bool respectInterval = false);
    }
}
