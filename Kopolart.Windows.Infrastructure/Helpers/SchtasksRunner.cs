using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Kopolart.Windows.Infrastructure.Helpers
{
    /// <summary>
    /// Runs <c>schtasks.exe</c> safely with async stderr reading so full pipe buffers
    /// cannot deadlock the child process.
    /// </summary>
    public static class SchtasksRunner
    {
        private const int DefaultTimeoutMs = 20000;

        public static (int ExitCode, string StdOut, string StdErr) RunWithOutput(params string[] arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                foreach (var argument in arguments)
                {
                    startInfo.ArgumentList.Add(argument);
                }

                using var process = Process.Start(startInfo);
                if (process == null)
                {
                    return (-1, string.Empty, "Failed to start schtasks.exe");
                }

                // Read stderr asynchronously before reading stdout so neither pipe buffer can fill and deadlock.
                Task<string> stdErrTask = process.StandardError.ReadToEndAsync();
                string stdOut = process.StandardOutput.ReadToEnd();

                if (!process.WaitForExit(DefaultTimeoutMs))
                {
                    try { process.Kill(entireProcessTree: true); }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[SchtasksRunner] Failed to kill timed-out process tree: {ex.Message}");
                    }
                    return (-1, string.Empty, "Timeout");
                }

                string stdErr = stdErrTask.GetAwaiter().GetResult();

                if (process.ExitCode != 0)
                {
                    Debug.WriteLine($"[SchtasksRunner] schtasks {string.Join(' ', arguments)} -> {process.ExitCode}: {stdOut} {stdErr}");
                }

                return (process.ExitCode, stdOut, stdErr);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SchtasksRunner] schtasks failed: {ex.Message}");
                return (-1, string.Empty, ex.Message);
            }
        }
    }
}
