using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Infrastructure.Helpers;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kopolart.Windows.Infrastructure.Services
{
    /// <summary>
    /// Registers a per-user Windows Task Scheduler entry that launches the application with
    /// <c>--rss-check</c> every 3 days. That headless run shows the new-post toast even when the
    /// app is closed. No administrator rights are required (current-user task, limited privileges).
    /// </summary>
    public class WindowsBackgroundPostCheckService : IBackgroundPostCheckScheduler
    {
        public const string TaskName = "KopolartPostCheck";

        private const string CheckArgument = "--rss-check";
        private const int RunEveryDays = 3;

        private readonly SemaphoreSlim _syncGate = new(1, 1);

        public bool IsRegistered()
        {
            var (exitCode, _, _) = SchtasksRunner.RunWithOutput("/Query", "/TN", TaskName);
            return exitCode == 0;
        }

        public void Sync(bool notificationsEnabled)
        {
            _ = Task.Run(async () =>
            {
                await _syncGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (notificationsEnabled)
                    {
                        EnsureRegistered();
                    }
                    else
                    {
                        Unregister();
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[WindowsBackgroundPostCheck] Sync failed: {ex.Message}");
                }
                finally
                {
                    _syncGate.Release();
                }
            });
        }

        private void EnsureRegistered()
        {
            string? executablePath = AppPathHelper.GetTargetExecutablePath();
            if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
            {
                Debug.WriteLine("[WindowsBackgroundPostCheck] Executable path not resolved. Skipping task registration.");
                return;
            }

            // Re-register with /F whenever the task is missing OR points to a stale exe path (e.g. portable exe moved).
            var (queryExitCode, queryStdOut, _) = SchtasksRunner.RunWithOutput("/Query", "/TN", TaskName, "/FO", "LIST", "/V");
            if (queryExitCode == 0 && queryStdOut.Contains(executablePath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // First run one hour from now, then every N days.
            string startTime = DateTime.Now.AddHours(1).ToString("HH:mm", CultureInfo.InvariantCulture);

            var (exitCode, _, _) = SchtasksRunner.RunWithOutput(
                "/Create",
                "/F",
                "/TN", TaskName,
                "/TR", $"\"{executablePath}\" {CheckArgument}",
                "/SC", "DAILY",
                "/MO", RunEveryDays.ToString(CultureInfo.InvariantCulture),
                "/ST", startTime);

            if (exitCode != 0)
            {
                Debug.WriteLine($"[WindowsBackgroundPostCheck] Task creation failed with exit code {exitCode}.");
            }
        }

        private void Unregister()
        {
            if (!IsRegistered())
                return;

            var (exitCode, _, _) = SchtasksRunner.RunWithOutput("/Delete", "/TN", TaskName, "/F");
            if (exitCode != 0)
            {
                Debug.WriteLine($"[WindowsBackgroundPostCheck] Task deletion failed with exit code {exitCode}.");
            }
        }
    }
}
