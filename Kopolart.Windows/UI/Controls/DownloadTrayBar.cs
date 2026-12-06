using Kopolart.Windows.Domain.Helpers;
using Kopolart.Windows.UI.Constants;
using Kopolart.Windows.UI.Helpers;
using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Kopolart.Windows.UI.Controls
{
    /// <summary>
    /// Sleek in-window bottom download tray bar that displays concurrent and prompted
    /// WebView2 downloads without spawning separate per-file popup dialogs.
    /// </summary>
    public class DownloadTrayBar : UserControl
    {
        private readonly Panel _topBorder;
        private readonly Panel _headerPanel;
        private readonly Label _lblSummary;
        private readonly Button _btnClearDone;
        private readonly Button _btnClose;
        private readonly FlowLayoutPanel _cardsFlow;
        private readonly ToolTip _toolTip;
        private readonly List<DownloadItemCard> _cards = new();

        private bool _isDarkMode;

        public DownloadTrayBar(bool isDark)
        {
            _isDarkMode = isDark;
            _toolTip = new ToolTip();

            Height = 86;
            Dock = DockStyle.Bottom;
            Visible = false;
            RightToLeft = RightToLeft.Yes;
            Padding = new Padding(8, 6, 8, 6);

            _topBorder = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1
            };

            _headerPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 178,
                Padding = new Padding(6, 2, 4, 2)
            };

            _btnClose = new Button
            {
                Text = "×",
                Size = new Size(26, 26),
                Location = new Point(4, 2),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = FontManager.CreateFont(11F, FontStyle.Bold)
            };
            _btnClose.FlatAppearance.BorderSize = 0;
            _toolTip.SetToolTip(_btnClose, TextManager.GetString("DownloadTrayClose"));
            _btnClose.Click += (s, e) => Visible = false;

            _lblSummary = new Label
            {
                Location = new Point(34, 4),
                Size = new Size(138, 22),
                Font = FontManager.CreateFont(8.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };

            _btnClearDone = new Button
            {
                Text = TextManager.GetString("DownloadTrayClearDone"),
                Location = new Point(4, 38),
                Size = new Size(168, 28),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = FontManager.CreateFont(8F, FontStyle.Regular)
            };
            _btnClearDone.FlatAppearance.BorderSize = 1;
            _btnClearDone.Click += (s, e) => ClearCompletedCards();

            _headerPanel.Controls.Add(_btnClose);
            _headerPanel.Controls.Add(_lblSummary);
            _headerPanel.Controls.Add(_btnClearDone);

            _cardsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };

            Controls.Add(_cardsFlow);
            Controls.Add(_headerPanel);
            Controls.Add(_topBorder);

            ApplyDarkMode(isDark);
        }

        public void TrackDownload(CoreWebView2DownloadOperation operation, string filePath)
        {
            if (IsDisposed || operation == null || string.IsNullOrWhiteSpace(filePath))
                return;

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => TrackDownload(operation, filePath)));
                return;
            }

            var card = new DownloadItemCard(operation, filePath, _isDarkMode, RemoveCard, UpdateSummary);
            _cards.Add(card);
            _cardsFlow.Controls.Add(card);
            _cardsFlow.Controls.SetChildIndex(card, 0);

            Visible = true;
            UpdateSummary();
        }

        public void ApplyDarkMode(bool isDark)
        {
            _isDarkMode = isDark;
            if (IsDisposed) return;

            if (SystemAccessibility.IsHighContrast)
            {
                BackColor = SystemColors.Window;
                _topBorder.BackColor = SystemColors.WindowText;
                _lblSummary.ForeColor = SystemColors.WindowText;
                _btnClose.BackColor = SystemColors.Window;
                _btnClose.ForeColor = SystemColors.WindowText;
                _btnClearDone.BackColor = SystemColors.Window;
                _btnClearDone.ForeColor = SystemColors.WindowText;
                _btnClearDone.FlatAppearance.BorderColor = SystemColors.WindowText;
            }
            else if (isDark)
            {
                BackColor = UIConstants.DarkMode.CardBackgroundDark;
                _topBorder.BackColor = Color.FromArgb(60, 60, 65);
                _lblSummary.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                _btnClose.BackColor = Color.Transparent;
                _btnClose.ForeColor = Color.FromArgb(190, 190, 190);
                _btnClearDone.BackColor = Color.FromArgb(45, 45, 50);
                _btnClearDone.ForeColor = UIConstants.DarkMode.ThemeColor;
                _btnClearDone.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 88);
            }
            else
            {
                BackColor = Color.FromArgb(249, 247, 244);
                _topBorder.BackColor = Color.FromArgb(225, 218, 208);
                _lblSummary.ForeColor = Color.FromArgb(74, 59, 42);
                _btnClose.BackColor = Color.Transparent;
                _btnClose.ForeColor = Color.FromArgb(110, 95, 78);
                _btnClearDone.BackColor = Color.White;
                _btnClearDone.ForeColor = Color.FromArgb(95, 75, 55);
                _btnClearDone.FlatAppearance.BorderColor = Color.FromArgb(205, 195, 180);
            }

            foreach (var card in _cards)
            {
                card.ApplyTheme(isDark);
            }
        }

        private void ClearCompletedCards()
        {
            var toRemove = _cards.Where(c => !c.IsInProgress).ToList();
            foreach (var card in toRemove)
            {
                RemoveCard(card);
            }
        }

        private void RemoveCard(DownloadItemCard card)
        {
            if (IsDisposed) return;
            _cards.Remove(card);
            _cardsFlow.Controls.Remove(card);
            card.Dispose();

            if (_cards.Count == 0)
            {
                Visible = false;
            }
            else
            {
                UpdateSummary();
            }
        }

        private void UpdateSummary()
        {
            if (IsDisposed) return;
            int activeCount = _cards.Count(c => c.IsInProgress);
            _lblSummary.Text = activeCount > 0
                ? string.Format(TextManager.GetString("DownloadTrayActiveCount"), PersianNumberHelper.ToPersianDigits(activeCount.ToString()))
                : TextManager.GetString("MenuDownloads");
            _btnClearDone.Enabled = _cards.Any(c => !c.IsInProgress);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var card in _cards.ToList())
                {
                    card.Dispose();
                }
                _cards.Clear();
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class DownloadItemCard : Panel
        {
            private readonly CoreWebView2DownloadOperation _operation;
            private readonly string _filePath;
            private readonly Action<DownloadItemCard> _onRemove;
            private readonly Action _onStateUpdated;

            private readonly Label _lblName;
            private readonly Label _lblStatus;
            private readonly ProgressBar _progressBar;
            private readonly Button _btnCancelOrDismiss;
            private readonly Button _btnOpenFile;
            private readonly Button _btnOpenFolder;

            private bool _unsubscribed;

            public bool IsInProgress { get; private set; } = true;

            public DownloadItemCard(
                CoreWebView2DownloadOperation operation,
                string filePath,
                bool isDark,
                Action<DownloadItemCard> onRemove,
                Action onStateUpdated)
            {
                _operation = operation;
                _filePath = filePath;
                _onRemove = onRemove;
                _onStateUpdated = onStateUpdated;

                Size = new Size(256, 68);
                Margin = new Padding(4, 2, 4, 2);
                Padding = new Padding(8, 5, 8, 5);
                BorderStyle = BorderStyle.FixedSingle;

                _lblName = new Label
                {
                    Location = new Point(32, 4),
                    Size = new Size(214, 18),
                    Font = FontManager.CreateFont(8.5F, FontStyle.Bold),
                    Text = Path.GetFileName(filePath),
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleRight
                };

                _btnCancelOrDismiss = new Button
                {
                    Text = "×",
                    Location = new Point(4, 3),
                    Size = new Size(24, 20),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Font = FontManager.CreateFont(9.5F, FontStyle.Bold)
                };
                _btnCancelOrDismiss.FlatAppearance.BorderSize = 0;
                _btnCancelOrDismiss.Click += OnCancelOrDismissClick;

                _progressBar = new ProgressBar
                {
                    Location = new Point(8, 26),
                    Size = new Size(238, 8),
                    Style = ProgressBarStyle.Continuous
                };

                _lblStatus = new Label
                {
                    Location = new Point(110, 39),
                    Size = new Size(136, 20),
                    Font = FontManager.CreateFont(7.8F, FontStyle.Regular),
                    TextAlign = ContentAlignment.MiddleRight,
                    AutoEllipsis = true
                };

                _btnOpenFile = new Button
                {
                    Text = TextManager.GetString("DownloadTrayOpenFile"),
                    Location = new Point(58, 38),
                    Size = new Size(50, 22),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Font = FontManager.CreateFont(7.5F, FontStyle.Regular),
                    Visible = false
                };
                _btnOpenFile.FlatAppearance.BorderSize = 1;
                _btnOpenFile.Click += (s, e) => TryOpenFile();

                _btnOpenFolder = new Button
                {
                    Text = TextManager.GetString("DownloadTrayOpenFolder"),
                    Location = new Point(6, 38),
                    Size = new Size(48, 22),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Font = FontManager.CreateFont(7.5F, FontStyle.Regular),
                    Visible = false
                };
                _btnOpenFolder.FlatAppearance.BorderSize = 1;
                _btnOpenFolder.Click += (s, e) => TryOpenFolder();

                Controls.Add(_lblName);
                Controls.Add(_btnCancelOrDismiss);
                Controls.Add(_progressBar);
                Controls.Add(_lblStatus);
                Controls.Add(_btnOpenFile);
                Controls.Add(_btnOpenFolder);

                _operation.BytesReceivedChanged += OnBytesReceivedChanged;
                _operation.StateChanged += OnStateChanged;

                ApplyTheme(isDark);
                RefreshProgress();
                RefreshState();
            }

            public void ApplyTheme(bool isDark)
            {
                if (IsDisposed) return;

                if (SystemAccessibility.IsHighContrast)
                {
                    BackColor = SystemColors.Window;
                    _lblName.ForeColor = SystemColors.WindowText;
                    _lblStatus.ForeColor = SystemColors.WindowText;
                    _btnCancelOrDismiss.ForeColor = SystemColors.WindowText;
                    _btnOpenFile.ForeColor = SystemColors.WindowText;
                    _btnOpenFolder.ForeColor = SystemColors.WindowText;
                    return;
                }

                if (isDark)
                {
                    BackColor = Color.FromArgb(40, 40, 44);
                    _lblName.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                    _lblStatus.ForeColor = Color.FromArgb(180, 180, 185);
                    _btnCancelOrDismiss.ForeColor = Color.FromArgb(190, 190, 195);
                    _btnOpenFile.BackColor = UIConstants.DarkMode.ThemeColor;
                    _btnOpenFile.ForeColor = Color.White;
                    _btnOpenFile.FlatAppearance.BorderColor = UIConstants.DarkMode.ThemeColor;
                    _btnOpenFolder.BackColor = Color.FromArgb(55, 55, 60);
                    _btnOpenFolder.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                    _btnOpenFolder.FlatAppearance.BorderColor = Color.FromArgb(85, 85, 92);
                }
                else
                {
                    BackColor = Color.White;
                    _lblName.ForeColor = Color.FromArgb(55, 44, 32);
                    _lblStatus.ForeColor = Color.FromArgb(105, 95, 85);
                    _btnCancelOrDismiss.ForeColor = Color.FromArgb(120, 105, 90);
                    _btnOpenFile.BackColor = UIConstants.ThemeColor;
                    _btnOpenFile.ForeColor = Color.FromArgb(74, 59, 42);
                    _btnOpenFile.FlatAppearance.BorderColor = UIConstants.ThemeColor;
                    _btnOpenFolder.BackColor = Color.FromArgb(245, 242, 238);
                    _btnOpenFolder.ForeColor = Color.FromArgb(74, 59, 42);
                    _btnOpenFolder.FlatAppearance.BorderColor = Color.FromArgb(205, 195, 180);
                }
            }

            private void OnBytesReceivedChanged(object? sender, object e)
            {
                if (IsDisposed) return;
                if (InvokeRequired)
                {
                    try { BeginInvoke(new Action(RefreshProgress)); } catch { }
                    return;
                }
                RefreshProgress();
            }

            private void OnStateChanged(object? sender, object e)
            {
                if (IsDisposed) return;
                if (InvokeRequired)
                {
                    try { BeginInvoke(new Action(RefreshState)); } catch { }
                    return;
                }
                RefreshState();
            }

            private void RefreshProgress()
            {
                if (IsDisposed || !IsInProgress) return;
                try
                {
                    long received = _operation.BytesReceived;
                    ulong? total = _operation.TotalBytesToReceive;
                    double receivedMb = received / (1024.0 * 1024.0);

                    if (total.HasValue && total.Value > 0)
                    {
                        int percent = Math.Clamp((int)((double)received / total.Value * 100), 0, 100);
                        double totalMb = total.Value / (1024.0 * 1024.0);
                        _progressBar.Style = ProgressBarStyle.Continuous;
                        _progressBar.Value = percent;
                        _lblStatus.Text = $"{PersianNumberHelper.ToPersianDigits(percent.ToString())}٪ ({receivedMb:0.0}/{totalMb:0.0} MB)";
                    }
                    else
                    {
                        _progressBar.Style = ProgressBarStyle.Marquee;
                        _lblStatus.Text = $"{receivedMb:0.0} MB";
                    }
                }
                catch
                {
                    // Operation may already be disposed
                }
            }

            private void RefreshState()
            {
                if (IsDisposed) return;
                try
                {
                    var state = _operation.State;
                    if (state == CoreWebView2DownloadState.InProgress)
                    {
                        IsInProgress = true;
                        return;
                    }

                    IsInProgress = false;
                    Unsubscribe();
                    _progressBar.Style = ProgressBarStyle.Continuous;

                    if (state == CoreWebView2DownloadState.Completed)
                    {
                        _progressBar.Value = 100;
                        _lblStatus.Text = TextManager.GetString("DownloadTrayCompleted");
                        _btnOpenFile.Visible = true;
                        _btnOpenFolder.Visible = true;
                    }
                    else
                    {
                        _lblStatus.Text = _operation.InterruptReason == CoreWebView2DownloadInterruptReason.UserCanceled
                            ? TextManager.GetString("DownloadTrayCancelled")
                            : TextManager.GetString("DownloadTrayFailed");
                    }

                    _onStateUpdated();
                }
                catch
                {
                    IsInProgress = false;
                    Unsubscribe();
                    _onStateUpdated();
                }
            }

            private void OnCancelOrDismissClick(object? sender, EventArgs e)
            {
                if (IsInProgress)
                {
                    try
                    {
                        if (_operation.State == CoreWebView2DownloadState.InProgress)
                        {
                            _operation.Cancel();
                        }
                    }
                    catch { }
                    IsInProgress = false;
                    Unsubscribe();
                }
                _onRemove(this);
            }

            private void TryOpenFile()
            {
                try
                {
                    if (File.Exists(_filePath))
                    {
                        Process.Start(new ProcessStartInfo(_filePath) { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[DownloadTrayBar] OpenFile failed: {ex.Message}");
                }
            }

            private void TryOpenFolder()
            {
                try
                {
                    if (File.Exists(_filePath))
                    {
                        Process.Start("explorer.exe", $"/select,\"{_filePath}\"");
                    }
                    else
                    {
                        string dir = Path.GetDirectoryName(_filePath) ?? "";
                        if (Directory.Exists(dir))
                        {
                            Process.Start("explorer.exe", $"\"{dir}\"");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[DownloadTrayBar] OpenFolder failed: {ex.Message}");
                }
            }

            private void Unsubscribe()
            {
                if (_unsubscribed) return;
                _unsubscribed = true;
                try
                {
                    _operation.BytesReceivedChanged -= OnBytesReceivedChanged;
                    _operation.StateChanged -= OnStateChanged;
                }
                catch { }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    Unsubscribe();
                }
                base.Dispose(disposing);
            }
        }
    }
}
