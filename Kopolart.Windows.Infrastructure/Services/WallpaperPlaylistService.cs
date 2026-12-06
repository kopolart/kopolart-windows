using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Models;
using System;
using System.IO;
using System.Linq;

namespace Kopolart.Windows.Infrastructure.Services
{
    public sealed class WallpaperPlaylistService : IWallpaperPlaylistService
    {
        private readonly ISettingsManager _settingsManager;
        private readonly IWallpaperService _wallpaperService;
        private readonly IWallpaperRotationScheduler? _scheduler;

        public WallpaperPlaylistService(
            ISettingsManager settingsManager,
            IWallpaperService wallpaperService,
            IWallpaperRotationScheduler? scheduler = null)
        {
            _settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
            _wallpaperService = wallpaperService ?? throw new ArgumentNullException(nameof(wallpaperService));
            _scheduler = scheduler;
        }

        public WallpaperPlaylistSettings GetSettings() => _settingsManager.GetWallpaperPlaylistSettings();

        public void UpdateSettings(WallpaperPlaylistSettings settings)
        {
            _settingsManager.SetWallpaperPlaylistSettings(settings);
            _scheduler?.Sync(settings);
        }

        public bool AddEntry(string fileName, string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return false;

            var settings = _settingsManager.GetWallpaperPlaylistSettings();
            if (settings.Entries.Any(e => string.Equals(e.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
                return false;

            settings.Entries.Add(new WallpaperPlaylistEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                FileName = string.IsNullOrWhiteSpace(fileName) ? Path.GetFileName(filePath) : fileName,
                FilePath = filePath,
                AddedAtUtc = DateTime.UtcNow
            });

            _settingsManager.SetWallpaperPlaylistSettings(settings);
            _scheduler?.Sync(settings);
            return true;
        }

        public bool RemoveEntry(string idOrPath)
        {
            if (string.IsNullOrWhiteSpace(idOrPath)) return false;

            var settings = _settingsManager.GetWallpaperPlaylistSettings();
            int removed = settings.Entries.RemoveAll(e =>
                string.Equals(e.Id, idOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.FilePath, idOrPath, StringComparison.OrdinalIgnoreCase));

            if (removed == 0) return false;

            if (settings.CurrentIndex >= settings.Entries.Count)
            {
                settings.CurrentIndex = settings.Entries.Count - 1;
            }

            _settingsManager.SetWallpaperPlaylistSettings(settings);
            _scheduler?.Sync(settings);
            return true;
        }

        public bool ContainsPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return false;
            return _settingsManager.GetWallpaperPlaylistSettings().Entries
                .Any(e => string.Equals(e.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
        }

        public void ClearEntries()
        {
            var settings = _settingsManager.GetWallpaperPlaylistSettings();
            settings.Entries.Clear();
            settings.CurrentIndex = -1;
            _settingsManager.SetWallpaperPlaylistSettings(settings);
            _scheduler?.Sync(settings);
        }

        public WallpaperSetResult RotateNext(bool respectInterval = false)
        {
            var settings = _settingsManager.GetWallpaperPlaylistSettings();

            if (respectInterval)
            {
                if (!settings.IsEnabled)
                    return WallpaperSetResult.Fail(WallpaperSetStatus.Failed, "Playlist disabled");

                if (settings.LastRotatedUtc.HasValue)
                {
                    double requiredHours = Math.Max(1, (int)settings.Interval * 24 - 1);
                    if ((DateTime.UtcNow - settings.LastRotatedUtc.Value).TotalHours < requiredHours)
                    {
                        return WallpaperSetResult.Fail(WallpaperSetStatus.Failed, "Interval not elapsed");
                    }
                }
            }

            settings.Entries = settings.Entries
                .Where(e => !string.IsNullOrWhiteSpace(e.FilePath) && File.Exists(e.FilePath))
                .ToList();

            if (settings.Entries.Count == 0)
            {
                settings.CurrentIndex = -1;
                _settingsManager.SetWallpaperPlaylistSettings(settings);
                _scheduler?.Sync(settings);
                return WallpaperSetResult.Fail(WallpaperSetStatus.FileMissing, "Playlist is empty");
            }

            int nextIndex;
            if (settings.Shuffle && settings.Entries.Count > 1)
            {
                do
                {
                    nextIndex = Random.Shared.Next(0, settings.Entries.Count);
                } while (nextIndex == settings.CurrentIndex);
            }
            else
            {
                nextIndex = (settings.CurrentIndex + 1) % settings.Entries.Count;
            }

            var selected = settings.Entries[nextIndex];
            string? monitorId = string.IsNullOrWhiteSpace(settings.MonitorId) ? null : settings.MonitorId;
            var result = _wallpaperService.SetWallpaper(selected.FilePath, monitorId, settings.Placement);

            if (result.Succeeded)
            {
                settings.CurrentIndex = nextIndex;
                settings.LastRotatedUtc = DateTime.UtcNow;
                _settingsManager.SetWallpaperPlaylistSettings(settings);
            }

            return result;
        }
    }
}
