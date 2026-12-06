using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Models;
using Kopolart.Windows.UI.Constants;
using Kopolart.Windows.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Kopolart.Windows.UI.Forms
{
    public class WallpaperPlaylistDialog : ThemedDialog
    {
        private readonly IWallpaperPlaylistService _playlistService;
        private readonly IWallpaperService _wallpaperService;
        private readonly List<WallpaperMonitorInfo> _monitors = new();
        private bool _isLoading;

        private CheckBox chkEnable = null!;
        private CheckBox chkShuffle = null!;
        private Label lblInterval = null!;
        private ComboBox cmbInterval = null!;
        private Label lblPlacement = null!;
        private ComboBox cmbPlacement = null!;
        private Label lblMonitor = null!;
        private ComboBox cmbMonitor = null!;
        private ListView lstEntries = null!;
        private Button btnRotateNow = null!;
        private Button btnRemove = null!;
        private Button btnClear = null!;
        private Button btnClose = null!;

        public WallpaperPlaylistDialog(
            IWallpaperPlaylistService playlistService,
            IWallpaperService wallpaperService,
            bool isDark)
            : base(isDark)
        {
            _playlistService = playlistService ?? throw new ArgumentNullException(nameof(playlistService));
            _wallpaperService = wallpaperService ?? throw new ArgumentNullException(nameof(wallpaperService));

            InitializeComponent();
            FontManager.ApplyCustomFont(this);
            LoadData();
            InitializeTheme();
        }

        private void InitializeComponent()
        {
            chkEnable = new CheckBox();
            chkShuffle = new CheckBox();
            lblInterval = new Label();
            cmbInterval = new ComboBox();
            lblPlacement = new Label();
            cmbPlacement = new ComboBox();
            lblMonitor = new Label();
            cmbMonitor = new ComboBox();
            lstEntries = new ListView();
            btnRotateNow = new Button();
            btnRemove = new Button();
            btnClear = new Button();
            btnClose = new Button();

            SuspendLayout();

            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = false;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(640, 480);
            MinimumSize = new Size(640, 480);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = TextManager.GetString("WallpaperPlaylistTitle");

            chkEnable.Text = TextManager.GetString("WallpaperPlaylistEnable");
            chkEnable.Location = new Point(340, 18);
            chkEnable.Size = new Size(280, 26);
            chkEnable.CheckAlign = ContentAlignment.MiddleRight;
            chkEnable.TextAlign = ContentAlignment.MiddleRight;
            chkEnable.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            chkEnable.CheckedChanged += (s, e) => SaveCurrentSettings();

            chkShuffle.Text = TextManager.GetString("WallpaperPlaylistShuffle");
            chkShuffle.Location = new Point(20, 18);
            chkShuffle.Size = new Size(290, 26);
            chkShuffle.CheckAlign = ContentAlignment.MiddleRight;
            chkShuffle.TextAlign = ContentAlignment.MiddleRight;
            chkShuffle.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkShuffle.CheckedChanged += (s, e) => SaveCurrentSettings();

            lblInterval.Text = TextManager.GetString("WallpaperPlaylistIntervalLabel");
            lblInterval.Location = new Point(525, 56);
            lblInterval.Size = new Size(95, 25);
            lblInterval.TextAlign = ContentAlignment.MiddleRight;
            lblInterval.Font = FontManager.CreateFont(9F, FontStyle.Regular);

            cmbInterval.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbInterval.Location = new Point(375, 55);
            cmbInterval.Size = new Size(145, 26);
            cmbInterval.Items.AddRange(new object[]
            {
                TextManager.GetString("WallpaperIntervalDaily"),
                TextManager.GetString("WallpaperInterval3Days"),
                TextManager.GetString("WallpaperIntervalWeekly")
            });
            cmbInterval.SelectedIndexChanged += (s, e) => SaveCurrentSettings();

            lblPlacement.Text = TextManager.GetString("WallpaperPlaylistPlacementLabel");
            lblPlacement.Location = new Point(275, 56);
            lblPlacement.Size = new Size(90, 25);
            lblPlacement.TextAlign = ContentAlignment.MiddleRight;
            lblPlacement.Font = FontManager.CreateFont(9F, FontStyle.Regular);

            cmbPlacement.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbPlacement.Location = new Point(145, 55);
            cmbPlacement.Size = new Size(125, 26);
            cmbPlacement.Items.AddRange(new object[]
            {
                TextManager.GetString("WallpaperPlacementFill"),
                TextManager.GetString("WallpaperPlacementFit"),
                TextManager.GetString("WallpaperPlacementStretch"),
                TextManager.GetString("WallpaperPlacementCenter"),
                TextManager.GetString("WallpaperPlacementTile"),
                TextManager.GetString("WallpaperPlacementSpan")
            });
            cmbPlacement.SelectedIndexChanged += (s, e) => SaveCurrentSettings();

            lblMonitor.Text = TextManager.GetString("WallpaperPlaylistMonitorLabel");
            lblMonitor.Location = new Point(525, 92);
            lblMonitor.Size = new Size(95, 25);
            lblMonitor.TextAlign = ContentAlignment.MiddleRight;
            lblMonitor.Font = FontManager.CreateFont(9F, FontStyle.Regular);

            cmbMonitor.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbMonitor.Location = new Point(20, 91);
            cmbMonitor.Size = new Size(500, 26);
            cmbMonitor.SelectedIndexChanged += (s, e) => SaveCurrentSettings();

            lstEntries.Location = new Point(20, 130);
            lstEntries.Size = new Size(600, 285);
            lstEntries.View = View.Details;
            lstEntries.FullRowSelect = true;
            lstEntries.MultiSelect = false;
            lstEntries.RightToLeft = RightToLeft.Yes;
            lstEntries.RightToLeftLayout = true;
            lstEntries.Columns.Add(TextManager.GetString("DownloadsColFile"), 220);
            lstEntries.Columns.Add(TextManager.GetString("DownloadsColPath"), 370);
            lstEntries.SelectedIndexChanged += (s, e) => UpdateButtonsState();

            btnRotateNow.Text = TextManager.GetString("WallpaperPlaylistRotateNow");
            btnRotateNow.Location = new Point(470, 428);
            btnRotateNow.Size = new Size(150, 34);
            btnRotateNow.FlatStyle = FlatStyle.Flat;
            btnRotateNow.FlatAppearance.BorderSize = 0;
            btnRotateNow.Cursor = Cursors.Hand;
            btnRotateNow.Font = FontManager.CreateFont(9F, FontStyle.Bold);
            btnRotateNow.Click += BtnRotateNow_Click;

            btnRemove.Text = TextManager.GetString("WallpaperPlaylistRemove");
            btnRemove.Location = new Point(320, 428);
            btnRemove.Size = new Size(140, 34);
            btnRemove.FlatStyle = FlatStyle.Flat;
            btnRemove.FlatAppearance.BorderSize = 1;
            btnRemove.Cursor = Cursors.Hand;
            btnRemove.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnRemove.Click += BtnRemove_Click;

            btnClear.Text = TextManager.GetString("WallpaperPlaylistClear");
            btnClear.Location = new Point(175, 428);
            btnClear.Size = new Size(135, 34);
            btnClear.FlatStyle = FlatStyle.Flat;
            btnClear.FlatAppearance.BorderSize = 1;
            btnClear.Cursor = Cursors.Hand;
            btnClear.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnClear.Click += BtnClear_Click;

            btnClose.Text = TextManager.GetString("Close");
            btnClose.Location = new Point(20, 428);
            btnClose.Size = new Size(120, 34);
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 1;
            btnClose.Cursor = Cursors.Hand;
            btnClose.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnClose.Click += (s, e) => Close();

            Controls.AddRange(new Control[]
            {
                chkEnable, chkShuffle, lblInterval, cmbInterval,
                lblPlacement, cmbPlacement, lblMonitor, cmbMonitor,
                lstEntries, btnRotateNow, btnRemove, btnClear, btnClose
            });

            ResumeLayout(false);
        }

        private void LoadData()
        {
            _isLoading = true;
            try
            {
                _monitors.Clear();
                cmbMonitor.Items.Clear();
                cmbMonitor.Items.Add(TextManager.GetString("WallpaperPlaylistAllMonitors"));
                int idx = 1;
                foreach (var monitor in _wallpaperService.GetMonitors())
                {
                    _monitors.Add(monitor);
                    string label = monitor.Width > 0 && monitor.Height > 0
                        ? $"#{idx} ({monitor.Width}×{monitor.Height})"
                        : $"#{idx}";
                    cmbMonitor.Items.Add(label);
                    idx++;
                }

                var settings = _playlistService.GetSettings();
                chkEnable.Checked = settings.IsEnabled;
                chkShuffle.Checked = settings.Shuffle;
                cmbInterval.SelectedIndex = settings.Interval switch
                {
                    WallpaperRotationInterval.Every3Days => 1,
                    WallpaperRotationInterval.Weekly => 2,
                    _ => 0
                };
                cmbPlacement.SelectedIndex = Math.Clamp((int)settings.Placement, 0, cmbPlacement.Items.Count - 1);

                int monitorIdx = 0;
                if (!string.IsNullOrWhiteSpace(settings.MonitorId))
                {
                    int found = _monitors.FindIndex(m => string.Equals(m.Id, settings.MonitorId, StringComparison.OrdinalIgnoreCase));
                    if (found >= 0) monitorIdx = found + 1;
                }
                cmbMonitor.SelectedIndex = monitorIdx;

                ReloadEntries(settings.Entries);
            }
            finally
            {
                _isLoading = false;
            }
        }

        private void ReloadEntries(List<WallpaperPlaylistEntry> entries)
        {
            lstEntries.Items.Clear();
            foreach (var entry in entries)
            {
                var item = new ListViewItem(entry.FileName) { Tag = entry };
                item.SubItems.Add(entry.FilePath);
                lstEntries.Items.Add(item);
            }
            UpdateButtonsState();
        }

        private void UpdateButtonsState()
        {
            bool hasItems = lstEntries.Items.Count > 0;
            btnRotateNow.Enabled = hasItems;
            btnClear.Enabled = hasItems;
            btnRemove.Enabled = lstEntries.SelectedItems.Count > 0;
        }

        private void SaveCurrentSettings()
        {
            if (_isLoading) return;

            var settings = _playlistService.GetSettings();
            settings.IsEnabled = chkEnable.Checked;
            settings.Shuffle = chkShuffle.Checked;
            settings.Interval = cmbInterval.SelectedIndex switch
            {
                1 => WallpaperRotationInterval.Every3Days,
                2 => WallpaperRotationInterval.Weekly,
                _ => WallpaperRotationInterval.Daily
            };
            settings.Placement = (WallpaperPlacement)Math.Clamp(cmbPlacement.SelectedIndex, 0, 5);
            settings.MonitorId = cmbMonitor.SelectedIndex > 0 && cmbMonitor.SelectedIndex - 1 < _monitors.Count
                ? _monitors[cmbMonitor.SelectedIndex - 1].Id
                : string.Empty;

            _playlistService.UpdateSettings(settings);
        }

        private void BtnRotateNow_Click(object? sender, EventArgs e)
        {
            var result = _playlistService.RotateNext(respectInterval: false);
            ReloadEntries(_playlistService.GetSettings().Entries);

            if (result.Succeeded)
            {
                CustomMessageBox.Show(this, TextManager.GetString("WallpaperPlaylistRotateSuccess"), TextManager.GetString("Success"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
            }
            else
            {
                CustomMessageBox.Show(this, TextManager.GetString("WallpaperPlaylistRotateFailed"), TextManager.GetString("Warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning, IsDark);
            }
        }

        private void BtnRemove_Click(object? sender, EventArgs e)
        {
            if (lstEntries.SelectedItems.Count > 0 && lstEntries.SelectedItems[0].Tag is WallpaperPlaylistEntry entry)
            {
                _playlistService.RemoveEntry(entry.Id);
                ReloadEntries(_playlistService.GetSettings().Entries);
            }
        }

        private void BtnClear_Click(object? sender, EventArgs e)
        {
            _playlistService.ClearEntries();
            ReloadEntries(_playlistService.GetSettings().Entries);
        }

        protected override void ApplyThemeColors(bool isDark)
        {
            if (isDark)
            {
                BackColor = UIConstants.DarkMode.BrandBackground;
                chkEnable.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkShuffle.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblInterval.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblPlacement.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblMonitor.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                cmbInterval.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                cmbInterval.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                cmbPlacement.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                cmbPlacement.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                cmbMonitor.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                cmbMonitor.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lstEntries.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                lstEntries.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                btnRotateNow.BackColor = UIConstants.DarkMode.ThemeColor;
                btnRotateNow.ForeColor = Color.White;
                btnRemove.ForeColor = UIConstants.DarkMode.DangerColor;
                btnRemove.FlatAppearance.BorderColor = UIConstants.DarkMode.DangerColor;
                btnClear.ForeColor = UIConstants.DarkMode.DangerColor;
                btnClear.FlatAppearance.BorderColor = UIConstants.DarkMode.DangerColor;
                btnClose.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                btnClose.FlatAppearance.BorderColor = Color.FromArgb(95, 95, 100);
            }
            else
            {
                BackColor = Color.White;
                chkEnable.ForeColor = Color.FromArgb(40, 40, 40);
                chkShuffle.ForeColor = Color.FromArgb(40, 40, 40);
                lblInterval.ForeColor = Color.FromArgb(74, 59, 42);
                lblPlacement.ForeColor = Color.FromArgb(74, 59, 42);
                lblMonitor.ForeColor = Color.FromArgb(74, 59, 42);
                cmbInterval.BackColor = Color.White;
                cmbInterval.ForeColor = Color.Black;
                cmbPlacement.BackColor = Color.White;
                cmbPlacement.ForeColor = Color.Black;
                cmbMonitor.BackColor = Color.White;
                cmbMonitor.ForeColor = Color.Black;
                lstEntries.BackColor = Color.White;
                lstEntries.ForeColor = Color.FromArgb(40, 40, 40);
                btnRotateNow.BackColor = UIConstants.ThemeColor;
                btnRotateNow.ForeColor = Color.FromArgb(74, 59, 42);
                btnRemove.ForeColor = UIConstants.DangerColor;
                btnRemove.FlatAppearance.BorderColor = UIConstants.DangerColor;
                btnClear.ForeColor = UIConstants.DangerColor;
                btnClear.FlatAppearance.BorderColor = UIConstants.DangerColor;
                btnClose.ForeColor = Color.FromArgb(74, 59, 42);
                btnClose.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
            }
        }
    }
}
