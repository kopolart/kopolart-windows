using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Models;
using Kopolart.Windows.Infrastructure.Helpers;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kopolart.Windows.Infrastructure.Services
{
    public sealed class WindowsWallpaperRotationScheduler : IWallpaperRotationScheduler
    {
        public const string TaskName = "KopolartWallpaperRotate";
        private const string RotateArgument = "--wallpaper-rotate";
        private readonly SemaphoreSlim _syncGate = new(1, 1);

        public void Sync(WallpaperPlaylistSettings settings)
        {
            _ = Task.Run(async () =>
            {
                await _syncGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (settings != null && settings.IsEnabled && settings.Entries.Count > 0)
                    {
                        EnsureRegistered(Math.Max(1, (int)settings.Interval));
                    }
                    else
                    {
                        Unregister();
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[WindowsWallpaperRotationScheduler] Sync failed: {ex.Message}");
                }
                finally
                {
                    _syncGate.Release();
                }
            });
        }

        private static void EnsureRegistered(int intervalDays)
        {
            string? executablePath = AppPathHelper.GetTargetExecutablePath();
            if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
                return;

            var (queryExitCode, queryStdOut, _) = SchtasksRunner.RunWithOutput("/Query", "/TN", TaskName, "/FO", "LIST", "/V");
            string daysStr = intervalDays.ToString(CultureInfo.InvariantCulture);
            if (queryExitCode == 0 && queryStdOut.Contains(executablePath, StringComparison.OrdinalIgnoreCase))
            {
                // Still re-register if interval changed or keep simple /F when needed
            }

            string startTime = DateTime.Now.AddHours(1).ToString("HH:mm", CultureInfo.InvariantCulture);
            SchtasksRunner.RunWithOutput(
                "/Create",
                "/F",
                "/TN", TaskName,
                "/TR", $"\"{executablePath}\" {RotateArgument}",
                "/SC", "DAILY",
                "/MO", daysStr,
                "/ST", startTime);
        }

        private static void Unregister()
        {
            var (queryExit, _, _) = SchtasksRunner.RunWithOutput("/Query", "/TN", TaskName);
            if (queryExit != 0)
                return;

            SchtasksRunner.RunWithOutput("/Delete", "/TN", TaskName, "/F");
        }
    }
}
