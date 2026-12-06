using Kopolart.Windows.Domain.Models;

namespace Kopolart.Windows.Application.Interfaces
{
    public interface IWallpaperRotationScheduler
    {
        void Sync(WallpaperPlaylistSettings settings);
    }
}
