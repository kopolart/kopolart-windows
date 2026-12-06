using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Application.Services;
using Kopolart.Windows.Domain.Models;
using Kopolart.Windows.Services;
using Kopolart.Windows.UI.Forms;
using Microsoft.Web.WebView2.Core;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace Kopolart.Windows.UI.Helpers
{
    /// <summary>
    /// Coordinates file downloads from WebView2, prompting user for file destination,
    /// tracking download progress, recording download history, and notifying via tray.
    /// </summary>
    public class WebViewDownloadCoordinator
    {
        private readonly Form _ownerForm;
        private readonly ISettingsManager _settingsManager;
        private readonly UsageTrackerService _usageTracker;
        private readonly Func<TrayIconManager?> _trayIconManagerProvider;
        private readonly Func<bool> _isDarkModeProvider;
        private readonly IDownloadService? _downloadService;
        private readonly Action<CoreWebView2DownloadOperation, string>? _onTrackDownload;

        private bool _isShowingSaveDialog;
        private string? _lastDownloadUri;
        private DateTime _lastDownloadTimeUtc;

        public WebViewDownloadCoordinator(
            Form ownerForm,
            ISettingsManager settingsManager,
            UsageTrackerService usageTracker,
            Func<TrayIconManager?> trayIconManagerProvider,
            Func<bool> isDarkModeProvider,
            IDownloadService? downloadService = null,
            Action<CoreWebView2DownloadOperation, string>? onTrackDownload = null)
        {
            _ownerForm = ownerForm ?? throw new ArgumentNullException(nameof(ownerForm));
            _settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
            _usageTracker = usageTracker ?? throw new ArgumentNullException(nameof(usageTracker));
            _trayIconManagerProvider = trayIconManagerProvider ?? throw new ArgumentNullException(nameof(trayIconManagerProvider));
            _isDarkModeProvider = isDarkModeProvider ?? throw new ArgumentNullException(nameof(isDarkModeProvider));
            _downloadService = downloadService;
            _onTrackDownload = onTrackDownload;
        }

        /// <summary>
        /// Downloads a file directly from a URL (e.g., "Download Again" from Downloads history)
        /// without navigating WebView2, so images/media are saved rather than displayed full-size.
        /// </summary>
        public void DownloadFromUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url) ||
                !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return;
            }

            if (_downloadService == null)
            {
                return;
            }

            string defaultFileName = Path.GetFileName(Uri.UnescapeDataString(uri.AbsolutePath));
            if (string.IsNullOrWhiteSpace(defaultFileName))
            {
                defaultFileName = "download";
            }

            if (_settingsManager.GetAutoSaveDownloadsWithoutPrompt())
            {
                string targetPath = ResolveUniqueAutoSavePath(defaultFileName);
                var progressForm = new DownloadProgressDialog(
                    url,
                    targetPath,
                    _downloadService,
                    bytes => RecordCompletedDownload(targetPath, url, bytes),
                    _isDarkModeProvider());
                progressForm.Show(_ownerForm);
                return;
            }

            if (_isShowingSaveDialog)
            {
                return;
            }

            _isShowingSaveDialog = true;
            try
            {
                using var saveFileDialog = new SaveFileDialog
                {
                    FileName = defaultFileName,
                    Filter = "All Files (*.*)|*.*"
                };

                if (saveFileDialog.ShowDialog(_ownerForm) == DialogResult.OK)
                {
                    string targetPath = saveFileDialog.FileName;
                    var progressForm = new DownloadProgressDialog(
                        url,
                        targetPath,
                        _downloadService,
                        bytes => RecordCompletedDownload(targetPath, url, bytes),
                        _isDarkModeProvider());
                    progressForm.Show(_ownerForm);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[WebViewDownloadCoordinator] DownloadFromUrl failed: {ex.Message}");
            }
            finally
            {
                _isShowingSaveDialog = false;
            }
        }

        public void HandleDownloadStarting(CoreWebView2DownloadStartingEventArgs e)
        {
            e.Handled = true;

            string currentUri = e.DownloadOperation?.Uri ?? "";

            // Guard against duplicate rapid download triggers for the same URL
            var now = DateTime.UtcNow;
            if (!string.IsNullOrEmpty(currentUri) &&
                string.Equals(currentUri, _lastDownloadUri, StringComparison.OrdinalIgnoreCase) &&
                (now - _lastDownloadTimeUtc).TotalMilliseconds < 2000)
            {
                Debug.WriteLine($"[WebViewDownloadCoordinator] Suppressed duplicate download event for: {currentUri}");
                e.Cancel = true;
                return;
            }

            // Auto-save mode: resolve a collision-free path immediately without opening SaveFileDialog,
            // so concurrent batch downloads never block or drop each other.
            if (_settingsManager.GetAutoSaveDownloadsWithoutPrompt())
            {
                _lastDownloadUri = currentUri;
                _lastDownloadTimeUtc = now;

                string defaultFileName = Path.GetFileName(e.ResultFilePath);
                if (string.IsNullOrWhiteSpace(defaultFileName))
                {
                    defaultFileName = "download";
                }

                string targetPath = ResolveUniqueAutoSavePath(defaultFileName);
                e.ResultFilePath = targetPath;

                var downloadOp = e.DownloadOperation;
                if (downloadOp != null)
                {
                    WireDownloadOperation(downloadOp, targetPath);
                }
                return;
            }

            // Guard against multiple SaveFileDialogs opening simultaneously
            if (_isShowingSaveDialog)
            {
                Debug.WriteLine($"[WebViewDownloadCoordinator] Suppressed concurrent download dialog for: {currentUri}");
                e.Cancel = true;
                return;
            }

            _lastDownloadUri = currentUri;
            _lastDownloadTimeUtc = now;
            _isShowingSaveDialog = true;

            // Take a deferral instead of blocking inside the WebView2 event with a modal
            // dialog — a nested message pump there stalls the browser's event dispatch
            // and allows reentrant WebView2 events mid-handler.
            var deferral = e.GetDeferral();

            _ownerForm.BeginInvoke(new Action(() =>
            {
                try
                {
                    string defaultFileName = Path.GetFileName(e.ResultFilePath);

                    using var saveFileDialog = new SaveFileDialog
                    {
                        FileName = defaultFileName,
                        Filter = "All Files (*.*)|*.*"
                    };

                    if (saveFileDialog.ShowDialog(_ownerForm) == DialogResult.OK)
                    {
                        string targetPath = saveFileDialog.FileName;
                        e.ResultFilePath = targetPath;

                        var downloadOp = e.DownloadOperation;
                        if (downloadOp != null)
                        {
                            WireDownloadOperation(downloadOp, targetPath);
                        }
                    }
                    else
                    {
                        e.Cancel = true;
                        try { e.DownloadOperation?.Cancel(); } catch { /* already gone */ }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Failed to handle download starting: {ex}");
                    e.Cancel = true;
                    try { e.DownloadOperation?.Cancel(); } catch { /* already gone */ }
                }
                finally
                {
                    _isShowingSaveDialog = false;
                    deferral.Complete();
                }
            }));
        }

        private void WireDownloadOperation(CoreWebView2DownloadOperation downloadOp, string targetPath)
        {
            downloadOp.StateChanged += (s, args) =>
            {
                if (downloadOp.State == CoreWebView2DownloadState.Completed)
                {
                    long? knownSize = downloadOp.TotalBytesToReceive.HasValue
                        ? (long)downloadOp.TotalBytesToReceive.Value
                        : null;
                    RecordCompletedDownload(targetPath, downloadOp.Uri ?? "", knownSize);
                }
            };

            if (_onTrackDownload != null)
            {
                _onTrackDownload(downloadOp, targetPath);
            }
            else
            {
                var progressForm = new DownloadProgressDialog(downloadOp, _isDarkModeProvider());
                progressForm.Show(_ownerForm);
            }
        }

        private string ResolveUniqueAutoSavePath(string fileName)
        {
            string targetDir = _settingsManager.GetDefaultDownloadFolder();
            if (string.IsNullOrWhiteSpace(targetDir) || !Directory.Exists(targetDir))
            {
                targetDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Downloads");
            }

            try
            {
                Directory.CreateDirectory(targetDir);
            }
            catch
            {
                targetDir = Path.GetTempPath();
            }

            string sanitized = string.Concat(fileName.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrWhiteSpace(sanitized))
            {
                sanitized = "download";
            }

            string candidate = Path.Combine(targetDir, sanitized);
            if (!File.Exists(candidate))
            {
                return candidate;
            }

            string baseName = Path.GetFileNameWithoutExtension(sanitized);
            string ext = Path.GetExtension(sanitized);
            int counter = 1;
            while (true)
            {
                candidate = Path.Combine(targetDir, $"{baseName} ({counter}){ext}");
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
                counter++;
            }
        }

        private void RecordCompletedDownload(string filePath, string url, long? knownSize)
        {
            try
            {
                long size = knownSize ?? (File.Exists(filePath) ? new FileInfo(filePath).Length : 0L);
                if (size > 0)
                {
                    _usageTracker.TrackInternetBytes(size);
                }

                var item = new DownloadedItem
                {
                    FileName = Path.GetFileName(filePath),
                    FilePath = filePath,
                    Url = url,
                    FileSizeBytes = size,
                    DownloadedAt = DateTime.Now,
                    Category = DownloadedItem.DetermineCategory(url, Path.GetFileName(filePath))
                };
                _settingsManager.AddDownloadedItem(item);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to record completed download: {ex.Message}");
            }

            var trayIcon = _trayIconManagerProvider();
            if (_ownerForm.InvokeRequired)
            {
                _ownerForm.BeginInvoke(new Action(() => trayIcon?.ShowDownloadComplete(filePath)));
            }
            else
            {
                trayIcon?.ShowDownloadComplete(filePath);
            }
        }
    }
}
