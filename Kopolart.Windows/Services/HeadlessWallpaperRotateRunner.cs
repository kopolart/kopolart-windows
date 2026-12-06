using Kopolart.Windows.Infrastructure.Services;
using Kopolart.Windows.Infrastructure.Settings;
using System;
using System.Diagnostics;

namespace Kopolart.Windows.Services
{
    internal static class HeadlessWallpaperRotateRunner
    {
        public const string CheckArgument = "--wallpaper-rotate";

        public static void Run()
        {
            try
            {
                using var settingsManager = new AppSettingsManager();
                var wallpaperService = new WindowsWallpaperService();
                var playlistService = new WallpaperPlaylistService(settingsManager, wallpaperService);
                playlistService.RotateNext(respectInterval: true);
                settingsManager.Flush();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[HeadlessWallpaperRotateRunner] Failed: {ex.Message}");
            }
        }
    }
}
