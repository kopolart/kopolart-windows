using Kopolart.Windows.UI.Constants;
using Kopolart.Windows.UI.Helpers;
using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.UI.Controllers;
using Microsoft.Web.WebView2.WinForms;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kopolart.Windows.UI.Forms
{
    public class SettingsDialog : ThemedDialog
    {
        private ISettingsManager _settingsManager;
        private IWebViewService _webViewService;
        private WebViewController _webViewController;
        private bool _saveRequested;
        private bool _revertRequested;

        private Label lblTitle = null!;
        private CheckBox chkStartMaximized = null!;
        private CheckBox chkOpenDashboardAtStartup = null!;
        private CheckBox chkShowNavLoading = null!;
        private CheckBox chkShowExitPrompt = null!;
        private CheckBox chkAutoStart = null!;
        private CheckBox chkMinimizeToTray = null!;
        private CheckBox chkShowShortcutClearCachePrompt = null!;
        private CheckBox chkClearCacheOnExit = null!;
        private Label lblCacheSize = null!;
        private CheckBox chkRestoreLastVisitedPage = null!;
        private CheckBox chkKeepDesktopShortcut = null!;
        private CheckBox chkNotifyNewContent = null!;
        private CheckBox chkAutoSaveDownloads = null!;
        private Label lblDownloadFolderTitle = null!;
        private Label lblDownloadFolderPath = null!;
        private Button btnChooseDownloadFolder = null!;
        private Button btnResetDownloadFolder = null!;
        private string _selectedDownloadFolder = "";
        private CheckBox chkDisableGpu = null!;
        private Label lblLayoutMode = null!;
        private ComboBox cmbLayoutMode = null!;
        private Button btnClearCache = null!;
        private Button btnClearCookies = null!;
        private Button btnClearAll = null!;
        private Button btnRevert = null!;
        private Button btnClose = null!;
        private Button btnExportData = null!;
        private Button btnImportData = null!;
        private GroupBox grpAccount = null!;
        private Label lblAccountStatus = null!;
        private Button btnAccountLogin = null!;
        private Button btnOpenProfile = null!;
        private GroupBox grpGeneral = null!;
        private GroupBox grpAppearance = null!;
        private GroupBox grpCache = null!;
        private GroupBox grpCloudSync = null!;
        private CheckBox chkAutoCloudSync = null!;
        private Label lblCloudSyncStatus = null!;
        private Button btnCloudSyncNow = null!;
        private Button btnCloudRestore = null!;
        private Button btnCloudSignOut = null!;
        private bool _isUpdatingCloudUi;
        private readonly DataBackupCoordinator? _backupCoordinator;
        private readonly ICloudSyncService? _cloudSyncService;
        private readonly IUserService? _userService;
        private readonly Action? _testNotificationAction;
        private int _titleClickCount;

        private const int TestNotificationClickCount = 5;

        public SettingsDialog(
            ISettingsManager settingsManager,
            IWebViewService webViewService,
            WebViewController webViewController,
            bool isDark = false,
            DataBackupCoordinator? backupCoordinator = null,
            Action? testNotificationAction = null,
            ICloudSyncService? cloudSyncService = null,
            IUserService? userService = null)
            : base(isDark)
        {
            _settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
            _webViewService = webViewService ?? throw new ArgumentNullException(nameof(webViewService));
            _webViewController = webViewController ?? throw new ArgumentNullException(nameof(webViewController));
            _backupCoordinator = backupCoordinator;
            _cloudSyncService = cloudSyncService;
            _userService = userService;
            _testNotificationAction = testNotificationAction;

            InitializeComponent();
            FontManager.ApplyCustomFont(this);
            LoadSettings();
            RefreshCloudSyncUi();
            InitializeTheme();

            // Hidden diagnostics: 5 clicks on the dialog title shows a sample new-post notification.
            lblTitle.Cursor = Cursors.Default;
            lblTitle.Click += OnTitleClicked;
        }

        private void OnTitleClicked(object? sender, EventArgs e)
        {
            if (_testNotificationAction == null || ++_titleClickCount < TestNotificationClickCount)
                return;

            _titleClickCount = 0;
            _testNotificationAction();
        }



        private void InitializeComponent()
        {
            lblTitle = new Label();
            chkStartMaximized = new CheckBox();
            chkOpenDashboardAtStartup = new CheckBox();
            chkShowNavLoading = new CheckBox();
            chkShowExitPrompt = new CheckBox();
            chkAutoStart = new CheckBox();
            chkMinimizeToTray = new CheckBox();
            chkShowShortcutClearCachePrompt = new CheckBox();
            chkClearCacheOnExit = new CheckBox();
            lblCacheSize = new Label();
            chkRestoreLastVisitedPage = new CheckBox();
            chkKeepDesktopShortcut = new CheckBox();
            chkNotifyNewContent = new CheckBox();
            chkAutoSaveDownloads = new CheckBox();
            lblDownloadFolderTitle = new Label();
            lblDownloadFolderPath = new Label();
            btnChooseDownloadFolder = new Button();
            btnResetDownloadFolder = new Button();
            chkDisableGpu = new CheckBox();
            lblLayoutMode = new Label();
            cmbLayoutMode = new ComboBox();
            btnClearCache = new Button();
            btnClearCookies = new Button();
            btnClearAll = new Button();
            btnExportData = new Button();
            btnImportData = new Button();
            btnRevert = new Button();
            btnClose = new Button();
            grpAccount = new GroupBox();
            lblAccountStatus = new Label();
            btnAccountLogin = new Button();
            btnOpenProfile = new Button();
            grpGeneral = new GroupBox();
            grpAppearance = new GroupBox();
            grpCache = new GroupBox();
            grpCloudSync = new GroupBox();
            chkAutoCloudSync = new CheckBox();
            lblCloudSyncStatus = new Label();
            btnCloudSyncNow = new Button();
            btnCloudRestore = new Button();
            btnCloudSignOut = new Button();
            
            SuspendLayout();

            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = false;

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(710, 738);
            MinimumSize = new Size(710, 738);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = TextManager.GetString("MenuSettings");
            BackColor = Color.White;

            lblTitle.Text = TextManager.GetString("SettingsTitle");
            lblTitle.Font = FontManager.CreateBlackFont(13.5F);
            lblTitle.AutoSize = true;
            lblTitle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblTitle.Location = new Point(710 - 20 - lblTitle.PreferredWidth, 12);

            // Group 0: Account
            grpAccount.Text = "حساب کاربری کپل‌آرت";
            grpAccount.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            grpAccount.Location = new Point(20, 44);
            grpAccount.Size = new Size(670, 62);

            lblAccountStatus.AutoSize = false;
            lblAccountStatus.Location = new Point(310, 22);
            lblAccountStatus.Size = new Size(345, 30);
            lblAccountStatus.TextAlign = ContentAlignment.MiddleRight;
            lblAccountStatus.Font = FontManager.CreateFont(9F, FontStyle.Bold);

            btnAccountLogin.Text = "ورود / ثبت‌نام";
            btnAccountLogin.Size = new Size(145, 30);
            btnAccountLogin.Location = new Point(15, 22);
            btnAccountLogin.Cursor = Cursors.Hand;
            btnAccountLogin.FlatStyle = FlatStyle.Flat;
            btnAccountLogin.FlatAppearance.BorderSize = 0;
            btnAccountLogin.Font = FontManager.CreateFont(8.8F, FontStyle.Bold);
            btnAccountLogin.Click += async (_, _) => await OnAccountLoginClickedAsync();

            btnOpenProfile.Text = "پروفایل در سایت";
            btnOpenProfile.Size = new Size(145, 30);
            btnOpenProfile.Location = new Point(150, 22);
            btnOpenProfile.Cursor = Cursors.Hand;
            btnOpenProfile.FlatStyle = FlatStyle.Flat;
            btnOpenProfile.FlatAppearance.BorderSize = 1;
            btnOpenProfile.Font = FontManager.CreateFont(8.8F, FontStyle.Regular);
            btnOpenProfile.Click += (_, _) => OnOpenProfileClicked();

            btnCloudSignOut.Text = "خروج از حساب";
            btnCloudSignOut.Size = new Size(125, 30);
            btnCloudSignOut.Location = new Point(15, 22);
            btnCloudSignOut.Cursor = Cursors.Hand;
            btnCloudSignOut.FlatStyle = FlatStyle.Flat;
            btnCloudSignOut.FlatAppearance.BorderSize = 1;
            btnCloudSignOut.Font = FontManager.CreateFont(8.8F, FontStyle.Regular);
            btnCloudSignOut.Click += async (_, _) => await OnCloudSignOutClickedAsync();

            grpAccount.Controls.Add(lblAccountStatus);
            grpAccount.Controls.Add(btnAccountLogin);
            grpAccount.Controls.Add(btnOpenProfile);
            grpAccount.Controls.Add(btnCloudSignOut);

            grpGeneral.Text = TextManager.GetString("SettingsTabGeneral");
            grpGeneral.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            grpGeneral.Location = new Point(20, 114);
            grpGeneral.Size = new Size(670, 198);

            grpAppearance.Text = TextManager.GetString("SettingsTabAppearance");
            grpAppearance.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            grpAppearance.Location = new Point(20, 320);
            grpAppearance.Size = new Size(670, 82);

            grpCache.Text = TextManager.GetString("SettingsDataCache");
            grpCache.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            grpCache.Location = new Point(20, 410);
            grpCache.Size = new Size(670, 172);

            // Group 1: General (Right Column: X=345, Width=310 | Left Column: X=15, Width=315)
            chkStartMaximized.Text = TextManager.GetString("SettingsStartMaximized");
            chkStartMaximized.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkStartMaximized.Location = new Point(345, 22);
            chkStartMaximized.Size = new Size(310, 24);
            chkStartMaximized.CheckAlign = ContentAlignment.MiddleRight;
            chkStartMaximized.TextAlign = ContentAlignment.MiddleRight;
            chkStartMaximized.AutoSize = false;

            chkOpenDashboardAtStartup.Text = TextManager.GetString("SettingsOpenDashboardAtStartup");
            chkOpenDashboardAtStartup.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkOpenDashboardAtStartup.Location = new Point(345, 49);
            chkOpenDashboardAtStartup.Size = new Size(310, 24);
            chkOpenDashboardAtStartup.CheckAlign = ContentAlignment.MiddleRight;
            chkOpenDashboardAtStartup.TextAlign = ContentAlignment.MiddleRight;
            chkOpenDashboardAtStartup.AutoSize = false;

            chkAutoStart.Text = TextManager.GetString("SettingsAutoStart");
            chkAutoStart.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkAutoStart.Location = new Point(345, 76);
            chkAutoStart.Size = new Size(310, 24);
            chkAutoStart.CheckAlign = ContentAlignment.MiddleRight;
            chkAutoStart.TextAlign = ContentAlignment.MiddleRight;
            chkAutoStart.AutoSize = false;

            chkMinimizeToTray.Text = TextManager.GetString("SettingsMinimizeToTray");
            chkMinimizeToTray.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkMinimizeToTray.Location = new Point(345, 103);
            chkMinimizeToTray.Size = new Size(310, 24);
            chkMinimizeToTray.CheckAlign = ContentAlignment.MiddleRight;
            chkMinimizeToTray.TextAlign = ContentAlignment.MiddleRight;
            chkMinimizeToTray.AutoSize = false;

            chkShowExitPrompt.Text = TextManager.GetString("SettingsShowExitPrompt");
            chkShowExitPrompt.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkShowExitPrompt.Location = new Point(15, 22);
            chkShowExitPrompt.Size = new Size(315, 24);
            chkShowExitPrompt.CheckAlign = ContentAlignment.MiddleRight;
            chkShowExitPrompt.TextAlign = ContentAlignment.MiddleRight;
            chkShowExitPrompt.AutoSize = false;

            chkRestoreLastVisitedPage.Text = TextManager.GetString("SettingsRestoreLastPage");
            chkRestoreLastVisitedPage.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkRestoreLastVisitedPage.Location = new Point(15, 49);
            chkRestoreLastVisitedPage.Size = new Size(315, 24);
            chkRestoreLastVisitedPage.CheckAlign = ContentAlignment.MiddleRight;
            chkRestoreLastVisitedPage.TextAlign = ContentAlignment.MiddleRight;
            chkRestoreLastVisitedPage.AutoSize = false;

            chkKeepDesktopShortcut.Text = TextManager.GetString("SettingsKeepDesktopShortcut");
            chkKeepDesktopShortcut.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkKeepDesktopShortcut.Location = new Point(15, 76);
            chkKeepDesktopShortcut.Size = new Size(315, 24);
            chkKeepDesktopShortcut.CheckAlign = ContentAlignment.MiddleRight;
            chkKeepDesktopShortcut.TextAlign = ContentAlignment.MiddleRight;
            chkKeepDesktopShortcut.AutoSize = false;

            chkNotifyNewContent.Text = TextManager.GetString("SettingsNotifyNewContent");
            chkNotifyNewContent.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkNotifyNewContent.Location = new Point(15, 103);
            chkNotifyNewContent.Size = new Size(315, 24);
            chkNotifyNewContent.CheckAlign = ContentAlignment.MiddleRight;
            chkNotifyNewContent.TextAlign = ContentAlignment.MiddleRight;
            chkNotifyNewContent.AutoSize = false;

            chkAutoSaveDownloads.Text = TextManager.GetString("SettingsAutoSaveDownloads");
            chkAutoSaveDownloads.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkAutoSaveDownloads.Location = new Point(15, 131);
            chkAutoSaveDownloads.Size = new Size(640, 24);
            chkAutoSaveDownloads.CheckAlign = ContentAlignment.MiddleRight;
            chkAutoSaveDownloads.TextAlign = ContentAlignment.MiddleRight;
            chkAutoSaveDownloads.AutoSize = false;

            lblDownloadFolderTitle.Text = TextManager.GetString("SettingsDownloadFolderLabel");
            lblDownloadFolderTitle.Font = FontManager.CreateFont(8.5F, FontStyle.Bold);
            lblDownloadFolderTitle.Location = new Point(505, 161);
            lblDownloadFolderTitle.Size = new Size(150, 28);
            lblDownloadFolderTitle.TextAlign = ContentAlignment.MiddleRight;
            lblDownloadFolderTitle.AutoSize = false;

            lblDownloadFolderPath.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);
            lblDownloadFolderPath.Location = new Point(205, 161);
            lblDownloadFolderPath.Size = new Size(295, 28);
            lblDownloadFolderPath.RightToLeft = RightToLeft.No;
            lblDownloadFolderPath.TextAlign = ContentAlignment.MiddleRight;
            lblDownloadFolderPath.AutoEllipsis = true;
            lblDownloadFolderPath.AutoSize = false;

            btnChooseDownloadFolder.Text = TextManager.GetString("SettingsChooseFolder");
            btnChooseDownloadFolder.Size = new Size(100, 28);
            btnChooseDownloadFolder.Location = new Point(98, 161);
            btnChooseDownloadFolder.Cursor = Cursors.Hand;
            btnChooseDownloadFolder.FlatStyle = FlatStyle.Flat;
            btnChooseDownloadFolder.FlatAppearance.BorderSize = 1;
            btnChooseDownloadFolder.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);
            btnChooseDownloadFolder.Click += BtnChooseDownloadFolder_Click;

            btnResetDownloadFolder.Text = TextManager.GetString("SettingsResetFolder");
            btnResetDownloadFolder.Size = new Size(77, 28);
            btnResetDownloadFolder.Location = new Point(15, 161);
            btnResetDownloadFolder.Cursor = Cursors.Hand;
            btnResetDownloadFolder.FlatStyle = FlatStyle.Flat;
            btnResetDownloadFolder.FlatAppearance.BorderSize = 1;
            btnResetDownloadFolder.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);
            btnResetDownloadFolder.Click += (s, e) =>
            {
                _selectedDownloadFolder = "";
                UpdateDownloadFolderDisplay();
            };

            grpGeneral.Controls.Add(chkStartMaximized);
            grpGeneral.Controls.Add(chkOpenDashboardAtStartup);
            grpGeneral.Controls.Add(chkAutoStart);
            grpGeneral.Controls.Add(chkMinimizeToTray);
            grpGeneral.Controls.Add(chkShowExitPrompt);
            grpGeneral.Controls.Add(chkRestoreLastVisitedPage);
            grpGeneral.Controls.Add(chkKeepDesktopShortcut);
            grpGeneral.Controls.Add(chkNotifyNewContent);
            grpGeneral.Controls.Add(chkAutoSaveDownloads);
            grpGeneral.Controls.Add(lblDownloadFolderTitle);
            grpGeneral.Controls.Add(lblDownloadFolderPath);
            grpGeneral.Controls.Add(btnChooseDownloadFolder);
            grpGeneral.Controls.Add(btnResetDownloadFolder);

            // Group 2: Appearance
            chkShowNavLoading.Text = TextManager.GetString("SettingsShowNavLoading");
            chkShowNavLoading.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkShowNavLoading.Location = new Point(345, 22);
            chkShowNavLoading.Size = new Size(310, 24);
            chkShowNavLoading.CheckAlign = ContentAlignment.MiddleRight;
            chkShowNavLoading.TextAlign = ContentAlignment.MiddleRight;
            chkShowNavLoading.AutoSize = false;

            chkDisableGpu.Text = TextManager.GetString("SettingsDisableGpu");
            chkDisableGpu.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkDisableGpu.Location = new Point(345, 49);
            chkDisableGpu.Size = new Size(310, 24);
            chkDisableGpu.CheckAlign = ContentAlignment.MiddleRight;
            chkDisableGpu.TextAlign = ContentAlignment.MiddleRight;
            chkDisableGpu.AutoSize = false;

            lblLayoutMode.Text = TextManager.GetString("SettingsLayoutMode") + ":";
            lblLayoutMode.Font = FontManager.CreateFont(9F, FontStyle.Bold);
            lblLayoutMode.Location = new Point(195, 24);
            lblLayoutMode.Size = new Size(125, 25);
            lblLayoutMode.RightToLeft = RightToLeft.No;
            lblLayoutMode.TextAlign = ContentAlignment.MiddleRight;
            lblLayoutMode.AutoSize = false;

            cmbLayoutMode.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbLayoutMode.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            cmbLayoutMode.Location = new Point(15, 22);
            cmbLayoutMode.Size = new Size(175, 26);
            cmbLayoutMode.Items.AddRange(new object[]
            {
                TextManager.GetString("LayoutDesktop"),
                TextManager.GetString("LayoutTablet"),
                TextManager.GetString("LayoutMobile")
            });

            grpAppearance.Controls.Add(chkShowNavLoading);
            grpAppearance.Controls.Add(chkDisableGpu);
            grpAppearance.Controls.Add(lblLayoutMode);
            grpAppearance.Controls.Add(cmbLayoutMode);

            // Group 3: Data, Cache & Backup
            chkShowShortcutClearCachePrompt.Text = TextManager.GetString("SettingsShowShortcutClearCachePrompt");
            chkShowShortcutClearCachePrompt.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkShowShortcutClearCachePrompt.Location = new Point(345, 22);
            chkShowShortcutClearCachePrompt.Size = new Size(310, 24);
            chkShowShortcutClearCachePrompt.CheckAlign = ContentAlignment.MiddleRight;
            chkShowShortcutClearCachePrompt.TextAlign = ContentAlignment.MiddleRight;
            chkShowShortcutClearCachePrompt.AutoSize = false;

            chkClearCacheOnExit.Text = TextManager.GetString("SettingsClearCacheOnExit");
            chkClearCacheOnExit.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkClearCacheOnExit.Location = new Point(15, 22);
            chkClearCacheOnExit.Size = new Size(315, 24);
            chkClearCacheOnExit.CheckAlign = ContentAlignment.MiddleRight;
            chkClearCacheOnExit.TextAlign = ContentAlignment.MiddleRight;
            chkClearCacheOnExit.AutoSize = false;

            lblCacheSize.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            lblCacheSize.Location = new Point(15, 50);
            lblCacheSize.Size = new Size(640, 22);
            lblCacheSize.RightToLeft = RightToLeft.No;
            lblCacheSize.TextAlign = ContentAlignment.MiddleRight;
            lblCacheSize.AutoSize = false;
            lblCacheSize.Text = string.Format(TextManager.GetString("SettingsCacheSize"), "...");

            btnClearCache.Text = TextManager.GetString("SettingsClearCache");
            btnClearCache.Size = new Size(205, 32);
            btnClearCache.Location = new Point(450, 77);
            btnClearCache.Cursor = Cursors.Hand;
            btnClearCache.FlatStyle = FlatStyle.Flat;
            btnClearCache.FlatAppearance.BorderSize = 1;
            btnClearCache.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnClearCache.Click += BtnClearCache_Click;

            btnClearCookies.Text = TextManager.GetString("SettingsClearCookies");
            btnClearCookies.Size = new Size(205, 32);
            btnClearCookies.Location = new Point(233, 77);
            btnClearCookies.Cursor = Cursors.Hand;
            btnClearCookies.FlatStyle = FlatStyle.Flat;
            btnClearCookies.FlatAppearance.BorderSize = 1;
            btnClearCookies.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnClearCookies.Click += BtnClearCookies_Click;

            btnClearAll.Text = TextManager.GetString("SettingsClearAll");
            btnClearAll.Size = new Size(205, 32);
            btnClearAll.Location = new Point(15, 77);
            btnClearAll.Cursor = Cursors.Hand;
            btnClearAll.FlatStyle = FlatStyle.Flat;
            btnClearAll.FlatAppearance.BorderSize = 1;
            btnClearAll.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnClearAll.Click += BtnClearAll_Click;

            btnExportData.Text = TextManager.GetString("ExportButtonText");
            btnExportData.Size = new Size(312, 34);
            btnExportData.Location = new Point(343, 122);
            btnExportData.Cursor = Cursors.Hand;
            btnExportData.FlatStyle = FlatStyle.Flat;
            btnExportData.FlatAppearance.BorderSize = 1;
            btnExportData.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnExportData.Click += async (s, e) =>
            {
                if (_backupCoordinator != null)
                {
                    await _backupCoordinator.ExportDataAsync();
                }
            };

            btnImportData.Text = TextManager.GetString("ImportButtonText");
            btnImportData.Size = new Size(312, 34);
            btnImportData.Location = new Point(15, 122);
            btnImportData.Cursor = Cursors.Hand;
            btnImportData.FlatStyle = FlatStyle.Flat;
            btnImportData.FlatAppearance.BorderSize = 1;
            btnImportData.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnImportData.Click += async (s, e) =>
            {
                if (_backupCoordinator != null)
                {
                    await _backupCoordinator.ImportDataAsync();
                    LoadSettings();
                }
            };

            grpCache.Controls.Add(chkShowShortcutClearCachePrompt);
            grpCache.Controls.Add(chkClearCacheOnExit);
            grpCache.Controls.Add(lblCacheSize);
            grpCache.Controls.Add(btnClearCache);
            grpCache.Controls.Add(btnClearCookies);
            grpCache.Controls.Add(btnClearAll);
            grpCache.Controls.Add(btnExportData);
            grpCache.Controls.Add(btnImportData);

            grpCloudSync.Text = "همگام‌سازی ابری کپل‌آرت";
            grpCloudSync.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            grpCloudSync.Location = new Point(20, 590);
            grpCloudSync.Size = new Size(670, 84);

            chkAutoCloudSync.Text = "فعال‌سازی همگام‌سازی خودکار ابری";
            chkAutoCloudSync.AutoSize = true;
            chkAutoCloudSync.Location = new Point(405, 22);
            chkAutoCloudSync.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            chkAutoCloudSync.CheckedChanged += OnAutoCloudSyncCheckedChanged;

            lblCloudSyncStatus.AutoSize = false;
            lblCloudSyncStatus.Location = new Point(15, 22);
            lblCloudSyncStatus.Size = new Size(380, 22);
            lblCloudSyncStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblCloudSyncStatus.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);

            btnCloudSyncNow.Text = "همگام‌سازی الان";
            btnCloudSyncNow.Size = new Size(312, 29);
            btnCloudSyncNow.Location = new Point(343, 47);
            btnCloudSyncNow.Cursor = Cursors.Hand;
            btnCloudSyncNow.FlatStyle = FlatStyle.Flat;
            btnCloudSyncNow.FlatAppearance.BorderSize = 1;
            btnCloudSyncNow.Font = FontManager.CreateFont(8.8F, FontStyle.Bold);
            btnCloudSyncNow.Click += async (_, _) => await OnCloudSyncNowClickedAsync();

            btnCloudRestore.Text = "بازیابی از ابر";
            btnCloudRestore.Size = new Size(312, 29);
            btnCloudRestore.Location = new Point(15, 47);
            btnCloudRestore.Cursor = Cursors.Hand;
            btnCloudRestore.FlatStyle = FlatStyle.Flat;
            btnCloudRestore.FlatAppearance.BorderSize = 1;
            btnCloudRestore.Font = FontManager.CreateFont(8.8F, FontStyle.Regular);
            btnCloudRestore.Click += async (_, _) => await OnCloudRestoreClickedAsync();

            grpCloudSync.Controls.Add(chkAutoCloudSync);
            grpCloudSync.Controls.Add(lblCloudSyncStatus);
            grpCloudSync.Controls.Add(btnCloudSyncNow);
            grpCloudSync.Controls.Add(btnCloudRestore);

            btnRevert.Text = TextManager.GetString("SettingsRevert");
            btnRevert.Size = new Size(325, 36);
            btnRevert.Location = new Point(365, 686);
            btnRevert.Cursor = Cursors.Hand;
            btnRevert.FlatStyle = FlatStyle.Flat;
            btnRevert.FlatAppearance.BorderSize = 1;
            btnRevert.Font = FontManager.CreateFont(9.5F, FontStyle.Regular);
            btnRevert.Click += BtnRevert_Click;

            btnClose.Text = TextManager.GetString("SaveAndClose");
            btnClose.Size = new Size(325, 36);
            btnClose.Location = new Point(20, 686);
            btnClose.Cursor = Cursors.Hand;
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            btnClose.Click += BtnClose_Click;

            Controls.Add(lblTitle);
            Controls.Add(grpAccount);
            Controls.Add(grpGeneral);
            Controls.Add(grpAppearance);
            Controls.Add(grpCache);
            Controls.Add(grpCloudSync);
            Controls.Add(btnRevert);
            Controls.Add(btnClose);

            AcceptButton = btnClose;

            ResumeLayout(false);
            PerformLayout();
        }

        private void LoadSettings()
        {
            chkStartMaximized.Checked = _settingsManager.GetStartMaximized();
            chkOpenDashboardAtStartup.Checked = _settingsManager.GetOpenDashboardAtStartup();
            chkShowNavLoading.Checked = _settingsManager.GetShowNavigationLoading();
            chkShowExitPrompt.Checked = _settingsManager.GetShowExitPrompt();
            chkAutoStart.Checked = _settingsManager.GetAutoStartEnabled();
            chkMinimizeToTray.Checked = _settingsManager.GetMinimizeToTrayEnabled();
            chkShowShortcutClearCachePrompt.Checked = _settingsManager.GetShowShortcutClearCachePrompt();
            chkClearCacheOnExit.Checked = _settingsManager.GetClearCacheOnExit();
            chkRestoreLastVisitedPage.Checked = _settingsManager.GetRestoreLastVisitedPage();
            chkKeepDesktopShortcut.Checked = _settingsManager.GetKeepDesktopShortcut();
            chkNotifyNewContent.Checked = _settingsManager.GetNotifyNewContent();
            chkAutoSaveDownloads.Checked = _settingsManager.GetAutoSaveDownloadsWithoutPrompt();
            _selectedDownloadFolder = _settingsManager.GetDefaultDownloadFolder();
            UpdateDownloadFolderDisplay();
            chkDisableGpu.Checked = _settingsManager.GetDisableGpuAcceleration();

            var mode = _settingsManager.GetLayoutMode();
            cmbLayoutMode.SelectedIndex = mode switch
            {
                "tablet" => 1,
                "mobile" => 2,
                _ => 0
            };

            UpdateCacheSizeDisplay();
        }

        private void UpdateDownloadFolderDisplay()
        {
            lblDownloadFolderPath.Text = string.IsNullOrWhiteSpace(_selectedDownloadFolder)
                ? TextManager.GetString("SettingsDownloadFolderDefault")
                : _selectedDownloadFolder;
            btnResetDownloadFolder.Enabled = !string.IsNullOrWhiteSpace(_selectedDownloadFolder);
        }

        private void BtnChooseDownloadFolder_Click(object? sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = TextManager.GetString("SettingsDownloadFolderLabel"),
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };

            if (!string.IsNullOrWhiteSpace(_selectedDownloadFolder) && System.IO.Directory.Exists(_selectedDownloadFolder))
            {
                dialog.InitialDirectory = _selectedDownloadFolder;
            }

            if (dialog.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                _selectedDownloadFolder = dialog.SelectedPath;
                UpdateDownloadFolderDisplay();
            }
        }

        private void UpdateCacheSizeDisplay()
        {
            Task.Run(() =>
            {
                long bytes = _webViewService.GetCacheSizeBytes();
                double mb = bytes / (1024.0 * 1024.0);
                string sizeStr = mb < 0.1 ? "< 0.1 MB" : $"{mb:F1} MB";
                string text = string.Format(TextManager.GetString("SettingsCacheSize"), sizeStr);
                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(() =>
                        {
                            if (!IsDisposed)
                            {
                                lblCacheSize.Text = text;
                            }
                        });
                    }
                    catch
                    {
                        // Form might be disposing
                    }
                }
            });
        }

        private void ApplyCommonButtonTheme()
        {
            btnClose.BackColor = UIConstants.ThemeColor;
            btnClose.ForeColor = Color.FromArgb(74, 59, 42);

            btnClearCache.BackColor = Color.Transparent;
            btnClearCache.ForeColor = UIConstants.DangerColor;
            btnClearCache.FlatAppearance.BorderColor = UIConstants.DangerColor;

            btnClearCookies.BackColor = Color.Transparent;
            btnClearCookies.ForeColor = UIConstants.DangerColor;
            btnClearCookies.FlatAppearance.BorderColor = UIConstants.DangerColor;

            btnClearAll.BackColor = Color.Transparent;
            btnClearAll.ForeColor = UIConstants.DangerColor;
            btnClearAll.FlatAppearance.BorderColor = UIConstants.DangerColor;

            btnRevert.BackColor = Color.Transparent;
            btnRevert.ForeColor = Color.FromArgb(120, 95, 68);
            btnRevert.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);

            btnExportData.BackColor = Color.Transparent;
            btnExportData.ForeColor = Color.FromArgb(120, 95, 68);
            btnExportData.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);

            btnImportData.BackColor = Color.Transparent;
            btnImportData.ForeColor = Color.FromArgb(120, 95, 68);
            btnImportData.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);

            btnChooseDownloadFolder.BackColor = Color.Transparent;
            btnChooseDownloadFolder.ForeColor = Color.FromArgb(120, 95, 68);
            btnChooseDownloadFolder.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);

            btnResetDownloadFolder.BackColor = Color.Transparent;
            btnResetDownloadFolder.ForeColor = Color.FromArgb(120, 95, 68);
            btnResetDownloadFolder.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
        }

        protected override void ApplyThemeColors(bool isDark)
        {
            ApplyCommonButtonTheme();
            if (isDark)
            {
                BackColor = UIConstants.DarkMode.BrandBackground;
                lblTitle.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkStartMaximized.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkOpenDashboardAtStartup.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkShowNavLoading.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkShowExitPrompt.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkAutoStart.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkMinimizeToTray.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkShowShortcutClearCachePrompt.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkClearCacheOnExit.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblCacheSize.ForeColor = Color.FromArgb(170, 170, 170);
                chkRestoreLastVisitedPage.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkKeepDesktopShortcut.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkNotifyNewContent.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                chkAutoSaveDownloads.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblDownloadFolderTitle.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblDownloadFolderPath.ForeColor = Color.FromArgb(180, 180, 180);
                btnChooseDownloadFolder.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnChooseDownloadFolder.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                btnResetDownloadFolder.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnResetDownloadFolder.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                chkDisableGpu.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblLayoutMode.ForeColor = UIConstants.DarkMode.ThemeColor;
                cmbLayoutMode.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                cmbLayoutMode.ForeColor = UIConstants.DarkMode.MenuStripForeColor;

                grpAccount.ForeColor = UIConstants.DarkMode.ThemeColor;
                lblAccountStatus.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                btnAccountLogin.BackColor = UIConstants.DarkMode.ThemeColor;
                btnAccountLogin.ForeColor = Color.White;
                btnOpenProfile.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnOpenProfile.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                grpGeneral.ForeColor = UIConstants.DarkMode.ThemeColor;
                grpAppearance.ForeColor = UIConstants.DarkMode.ThemeColor;
                grpCache.ForeColor = UIConstants.DarkMode.ThemeColor;
                
                btnClose.BackColor = UIConstants.DarkMode.ThemeColor;
                btnClose.ForeColor = Color.White;
                btnClearCache.ForeColor = UIConstants.DarkMode.DangerColor;
                btnClearCache.FlatAppearance.BorderColor = UIConstants.DarkMode.DangerColor;
                btnClearCookies.ForeColor = UIConstants.DarkMode.DangerColor;
                btnClearCookies.FlatAppearance.BorderColor = UIConstants.DarkMode.DangerColor;
                btnClearAll.ForeColor = UIConstants.DarkMode.DangerColor;
                btnClearAll.FlatAppearance.BorderColor = UIConstants.DarkMode.DangerColor;
                btnRevert.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnRevert.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);

                btnExportData.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnExportData.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                btnImportData.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnImportData.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);

                grpCloudSync.ForeColor = UIConstants.DarkMode.ThemeColor;
                chkAutoCloudSync.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                lblCloudSyncStatus.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                btnCloudSyncNow.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnCloudSyncNow.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                btnCloudRestore.ForeColor = UIConstants.DarkMode.ThemeColor;
                btnCloudRestore.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                btnCloudSignOut.ForeColor = UIConstants.DarkMode.DangerColor;
                btnCloudSignOut.FlatAppearance.BorderColor = UIConstants.DarkMode.DangerColor;
            }
            else
            {
                BackColor = Color.White;
                lblTitle.ForeColor = Color.FromArgb(30, 30, 30);
                chkStartMaximized.ForeColor = Color.FromArgb(30, 30, 30);
                chkOpenDashboardAtStartup.ForeColor = Color.FromArgb(30, 30, 30);
                chkShowNavLoading.ForeColor = Color.FromArgb(30, 30, 30);
                chkShowExitPrompt.ForeColor = Color.FromArgb(30, 30, 30);
                chkAutoStart.ForeColor = Color.FromArgb(30, 30, 30);
                chkMinimizeToTray.ForeColor = Color.FromArgb(30, 30, 30);
                chkShowShortcutClearCachePrompt.ForeColor = Color.FromArgb(30, 30, 30);
                chkClearCacheOnExit.ForeColor = Color.FromArgb(30, 30, 30);
                lblCacheSize.ForeColor = Color.FromArgb(100, 100, 100);
                chkRestoreLastVisitedPage.ForeColor = Color.FromArgb(30, 30, 30);
                chkKeepDesktopShortcut.ForeColor = Color.FromArgb(30, 30, 30);
                chkNotifyNewContent.ForeColor = Color.FromArgb(30, 30, 30);
                chkAutoSaveDownloads.ForeColor = Color.FromArgb(30, 30, 30);
                lblDownloadFolderTitle.ForeColor = Color.FromArgb(30, 30, 30);
                lblDownloadFolderPath.ForeColor = Color.FromArgb(100, 100, 100);
                chkDisableGpu.ForeColor = Color.FromArgb(30, 30, 30);
                lblLayoutMode.ForeColor = Color.FromArgb(74, 59, 42);
                cmbLayoutMode.BackColor = Color.White;
                cmbLayoutMode.ForeColor = Color.Black;

                grpAccount.ForeColor = Color.FromArgb(74, 59, 42);
                lblAccountStatus.ForeColor = Color.FromArgb(30, 30, 30);
                btnAccountLogin.BackColor = Color.FromArgb(140, 86, 52);
                btnAccountLogin.ForeColor = Color.White;
                btnOpenProfile.ForeColor = Color.FromArgb(120, 95, 68);
                btnOpenProfile.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
                grpGeneral.ForeColor = Color.FromArgb(74, 59, 42);
                grpAppearance.ForeColor = Color.FromArgb(74, 59, 42);
                grpCache.ForeColor = Color.FromArgb(74, 59, 42);
                grpCloudSync.ForeColor = Color.FromArgb(74, 59, 42);
                chkAutoCloudSync.ForeColor = Color.FromArgb(30, 30, 30);
                lblCloudSyncStatus.ForeColor = Color.FromArgb(100, 100, 100);
                btnCloudSyncNow.ForeColor = Color.FromArgb(120, 95, 68);
                btnCloudSyncNow.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
                btnCloudRestore.ForeColor = Color.FromArgb(120, 95, 68);
                btnCloudRestore.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
                btnCloudSignOut.ForeColor = Color.FromArgb(192, 57, 43);
                btnCloudSignOut.FlatAppearance.BorderColor = Color.FromArgb(220, 150, 145);
            }
        }

        private void RefreshCloudSyncUi()
        {
            if (_cloudSyncService == null)
            {
                grpAccount.Enabled = false;
                grpCloudSync.Enabled = false;
                lblAccountStatus.Text = "سرویس حساب کاربری در دسترس نیست";
                lblCloudSyncStatus.Text = "سرویس همگام‌سازی در دسترس نیست";
                btnAccountLogin.Visible = false;
                btnOpenProfile.Visible = false;
                btnCloudSignOut.Visible = false;
                return;
            }

            _isUpdatingCloudUi = true;
            try
            {
                bool signedIn = _cloudSyncService.IsSignedIn;
                chkAutoCloudSync.Checked = _cloudSyncService.AutoSyncEnabled;
                btnAccountLogin.Visible = !signedIn;
                btnOpenProfile.Visible = signedIn;
                btnCloudSignOut.Visible = signedIn;
                btnCloudSyncNow.Visible = signedIn;
                btnCloudRestore.Visible = signedIn;

                if (!signedIn)
                {
                    lblAccountStatus.Text = "کاربر مهمان — وارد حساب کپل‌آرت شوید";
                    lblCloudSyncStatus.Text = "برای همگام‌سازی خودکار وارد حساب کپل‌آرت شوید";
                }
                else
                {
                    var label = string.IsNullOrWhiteSpace(_cloudSyncService.AccountLabel) ? "حساب متصل" : _cloudSyncService.AccountLabel.Trim();
                    var name = _cloudSyncService.DisplayName?.Trim();
                    var accountText = !string.IsNullOrWhiteSpace(name) && !string.Equals(name, label, StringComparison.OrdinalIgnoreCase)
                        ? $"{name} (\u2066{label}\u2069)"
                        : $"\u2066{label}\u2069";
                    lblAccountStatus.Text = !string.IsNullOrWhiteSpace(name) ? $"{name} عزیز • \u2066{label}\u2069" : accountText;
                    lblCloudSyncStatus.Text = _cloudSyncService.LastSyncUtc.HasValue
                        ? $"آخرین سینک: {_cloudSyncService.LastSyncUtc.Value.ToLocalTime():yyyy/MM/dd HH:mm}"
                        : "آماده همگام‌سازی";
                }
            }
            finally
            {
                _isUpdatingCloudUi = false;
            }
        }

        private async void OnAutoCloudSyncCheckedChanged(object? sender, EventArgs e)
        {
            if (_isUpdatingCloudUi || _cloudSyncService == null)
                return;

            if (chkAutoCloudSync.Checked && !_cloudSyncService.IsSignedIn)
            {
                using var loginDialog = new CloudLoginDialog(_cloudSyncService, IsDark);
                if (loginDialog.ShowDialog(this) != DialogResult.OK || loginDialog.VerifyResult == null)
                {
                    RefreshCloudSyncUi();
                    return;
                }

                RefreshCloudSyncUi();
                if (loginDialog.VerifyResult.HasRemoteBackup)
                {
                    var answer = CustomMessageBox.Show(
                        this,
                        "یک بکاپ ابری برای حساب شما پیدا شد. آیا می‌خواهید داده‌های ابری با اطلاعات فعلی ادغام شوند؟\n(در صورت انتخاب «خیر»، اطلاعات فعلی به‌عنوان بکاپ جدید ذخیره می‌شوند.)",
                        "بکاپ ابری پیدا شد",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question,
                        IsDark);

                    if (answer == DialogResult.Yes)
                    {
                        await ExecuteCloudRestoreAsync(Kopolart.Windows.Domain.Models.DataImportMode.Merge);
                        return;
                    }
                }

                await OnCloudSyncNowClickedAsync();
                return;
            }

            await _cloudSyncService.SetAutoSyncEnabledAsync(chkAutoCloudSync.Checked);
            if (chkAutoCloudSync.Checked)
                await _cloudSyncService.SyncNowAsync(silent: true);
            RefreshCloudSyncUi();
        }

        private async Task OnCloudSyncNowClickedAsync()
        {
            if (_cloudSyncService == null) return;
            btnCloudSyncNow.Enabled = false;
            try
            {
                var res = await _cloudSyncService.SyncNowAsync(silent: false);
                RefreshCloudSyncUi();
                if (res.Succeeded)
                {
                    CustomMessageBox.Show(
                        this,
                        res.Unchanged ? "اطلاعات شما از قبل با ابر هماهنگ است." : "پشتیبان ابری با موفقیت ذخیره شد.",
                        "همگام‌سازی ابری",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information,
                        IsDark);
                }
                else
                {
                    CustomMessageBox.Show(this, res.ErrorMessage ?? "ذخیره بکاپ ابری ناموفق بود.", TextManager.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error, IsDark);
                }
            }
            finally
            {
                btnCloudSyncNow.Enabled = true;
            }
        }

        private async Task OnCloudRestoreClickedAsync()
        {
            if (_cloudSyncService == null) return;
            var answer = CustomMessageBox.Show(
                this,
                "آیا می‌خواهید بکاپ ابری با اطلاعات فعلی ادغام شود؟\n(بله: ادغام هوشمند | خیر: جایگزینی کامل)",
                "بازیابی از ابر کپل‌آرت",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question,
                IsDark);

            if (answer == DialogResult.Cancel)
                return;

            await ExecuteCloudRestoreAsync(answer == DialogResult.Yes
                ? Kopolart.Windows.Domain.Models.DataImportMode.Merge
                : Kopolart.Windows.Domain.Models.DataImportMode.ReplaceAll);
        }

        private async Task ExecuteCloudRestoreAsync(Kopolart.Windows.Domain.Models.DataImportMode mode)
        {
            if (_cloudSyncService == null) return;
            btnCloudRestore.Enabled = false;
            try
            {
                var res = await _cloudSyncService.RestoreFromCloudAsync(mode);
                RefreshCloudSyncUi();
                LoadSettings();
                if (res.Succeeded)
                {
                    CustomMessageBox.Show(this, "اطلاعات با موفقیت از ابر بازیابی شدند.", "بازیابی موفق", MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
                }
                else
                {
                    CustomMessageBox.Show(this, res.ErrorMessage ?? "بازیابی از ابر ناموفق بود.", TextManager.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error, IsDark);
                }
            }
            finally
            {
                btnCloudRestore.Enabled = true;
            }
        }

        private async Task OnAccountLoginClickedAsync()
        {
            if (_cloudSyncService == null) return;
            using var loginDialog = new CloudLoginDialog(_cloudSyncService, IsDark);
            if (loginDialog.ShowDialog(this) != DialogResult.OK || loginDialog.VerifyResult == null)
            {
                RefreshCloudSyncUi();
                return;
            }

            RefreshCloudSyncUi();
            if (loginDialog.VerifyResult.HasRemoteBackup)
            {
                var answer = CustomMessageBox.Show(
                    this,
                    "یک بکاپ ابری برای حساب شما پیدا شد. آیا می‌خواهید داده‌های ابری با اطلاعات فعلی ادغام شوند؟\n(در صورت انتخاب «خیر»، اطلاعات فعلی به‌عنوان بکاپ جدید ذخیره می‌شوند.)",
                    "بکاپ ابری پیدا شد",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    IsDark);

                if (answer == DialogResult.Yes)
                {
                    await ExecuteCloudRestoreAsync(Kopolart.Windows.Domain.Models.DataImportMode.Merge);
                    return;
                }
            }

            await OnCloudSyncNowClickedAsync();
        }

        private void OnOpenProfileClicked()
        {
            if (_cloudSyncService == null || !_cloudSyncService.IsSignedIn)
                return;

            var uid = _cloudSyncService.UserId;
            var profileUrl = uid > 0
                ? $"https://kopolart.ir/user/{uid}"
                : "https://kopolart.ir/profile-edit";

            var wv = GetWebView2();
            if (wv?.CoreWebView2 != null)
            {
                wv.CoreWebView2.Navigate(profileUrl);
                Close();
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(profileUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to open profile URL: {ex.Message}");
            }
        }

        private async Task OnCloudSignOutClickedAsync()
        {
            if (_cloudSyncService == null) return;
            var confirm = CustomMessageBox.Show(
                this,
                "آیا مطمئن هستید که می‌خواهید از حساب کاربری خود خارج شوید؟ همگام‌سازی خودکار متوقف می‌شود اما اطلاعات محلی و بکاپ قبلی روی سرور حفظ می‌شوند.",
                "خروج از حساب کاربری",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                IsDark);

            if (confirm != DialogResult.Yes)
                return;

            await _cloudSyncService.SignOutAsync();
            await _webViewService.ClearAuthCookiesAsync(GetWebView2());
            _userService?.ClearUserInfo();
            RefreshCloudSyncUi();
        }

        private WebView2? GetWebView2()
        {
            var wv = _webViewController.WebView;
            return (wv != null && wv.CoreWebView2 != null) ? wv : null;
        }

        private async void BtnClearCache_Click(object? sender, EventArgs e)
        {
            var wv = GetWebView2();
            if (wv == null)
            {
                CustomMessageBox.Show(this, TextManager.GetString("SettingsWebViewNotInit"), TextManager.GetString("Wait"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
                return;
            }

            var result = CustomMessageBox.Show(this,
                TextManager.GetString("SettingsClearCacheConfirm"),
                TextManager.GetString("SettingsClearCache"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, IsDark);

            if (result == DialogResult.Yes)
            {
                btnClearCache.Enabled = false;
                btnClearCache.Text = TextManager.GetString("Clearing");
                try
                {
                    await _webViewService.ClearCacheOnlyAsync(wv);
                    UpdateCacheSizeDisplay();
                    CustomMessageBox.Show(this, TextManager.GetString("SettingsCacheCleared"), TextManager.GetString("Success"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
                }
                catch (Exception ex)
                {
                    CustomMessageBox.Show(this, $"{TextManager.GetString("Error")}: {ex.Message}", TextManager.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error, IsDark);
                }
                finally
                {
                    btnClearCache.Text = TextManager.GetString("SettingsClearCache");
                    btnClearCache.Enabled = true;
                }
            }
        }

        private async void BtnClearCookies_Click(object? sender, EventArgs e)
        {
            var wv = GetWebView2();
            if (wv == null)
            {
                CustomMessageBox.Show(this, TextManager.GetString("SettingsWebViewNotInit"), TextManager.GetString("Wait"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
                return;
            }

            var result = CustomMessageBox.Show(this,
                TextManager.GetString("SettingsClearCookiesConfirm"),
                TextManager.GetString("SettingsClearCookies"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, IsDark);

            if (result == DialogResult.Yes)
            {
                btnClearCookies.Enabled = false;
                btnClearCookies.Text = TextManager.GetString("Clearing");
                try
                {
                    await _webViewService.ClearCookiesOnlyAsync(wv);
                    if (_cloudSyncService is { IsSignedIn: true })
                    {
                        await _cloudSyncService.SignOutAsync();
                    }
                    _userService?.ClearUserInfo();
                    RefreshCloudSyncUi();
                    UpdateCacheSizeDisplay();
                    CustomMessageBox.Show(this, TextManager.GetString("SettingsCookiesCleared"), TextManager.GetString("Success"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
                }
                catch (Exception ex)
                {
                    CustomMessageBox.Show(this, $"{TextManager.GetString("Error")}: {ex.Message}", TextManager.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error, IsDark);
                }
                finally
                {
                    btnClearCookies.Text = TextManager.GetString("SettingsClearCookies");
                    btnClearCookies.Enabled = true;
                }
            }
        }

        private async void BtnClearAll_Click(object? sender, EventArgs e)
        {
            var wv = GetWebView2();
            if (wv == null)
            {
                CustomMessageBox.Show(this, TextManager.GetString("SettingsWebViewNotInit"), TextManager.GetString("Wait"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
                return;
            }

            var result = CustomMessageBox.Show(this,
                TextManager.GetString("SettingsClearAllConfirm"),
                TextManager.GetString("SettingsClearAll"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, IsDark);

            if (result == DialogResult.Yes)
            {
                btnClearAll.Enabled = false;
                btnClearAll.Text = TextManager.GetString("Clearing");
                try
                {
                    await _webViewService.ClearAllBrowsingDataAsync(wv);
                    if (_cloudSyncService is { IsSignedIn: true })
                    {
                        await _cloudSyncService.SignOutAsync();
                    }
                    _userService?.ClearUserInfo();
                    RefreshCloudSyncUi();
                    UpdateCacheSizeDisplay();
                    CustomMessageBox.Show(this, TextManager.GetString("SettingsAllCleared"), TextManager.GetString("Success"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
                }
                catch (Exception ex)
                {
                    CustomMessageBox.Show(this, $"{TextManager.GetString("Error")}: {ex.Message}", TextManager.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error, IsDark);
                }
                finally
                {
                    btnClearAll.Text = TextManager.GetString("SettingsClearAll");
                    btnClearAll.Enabled = true;
                }
            }
        }

        private void BtnRevert_Click(object? sender, EventArgs e)
        {
            var result = CustomMessageBox.Show(this,
                TextManager.GetString("SettingsRevertConfirm"),
                TextManager.GetString("SettingsRevert"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, IsDark);

            if (result == DialogResult.Yes)
            {
                // Stage the defaults in the dialog; they are persisted only when the user saves.
                _revertRequested = true;
                ResetControlsToDefaults();
            }
        }

        private void ResetControlsToDefaults()
        {
            chkStartMaximized.Checked = true;
            chkOpenDashboardAtStartup.Checked = true;
            chkShowNavLoading.Checked = true;
            chkShowExitPrompt.Checked = true;
            chkAutoStart.Checked = false;
            chkMinimizeToTray.Checked = false;
            chkShowShortcutClearCachePrompt.Checked = true;
            chkClearCacheOnExit.Checked = false;
            chkRestoreLastVisitedPage.Checked = false;
            chkKeepDesktopShortcut.Checked = true;
            chkNotifyNewContent.Checked = true;
            chkAutoSaveDownloads.Checked = false;
            _selectedDownloadFolder = "";
            UpdateDownloadFolderDisplay();
            chkDisableGpu.Checked = false;
            cmbLayoutMode.SelectedIndex = 0;
        }

        private void BtnClose_Click(object? sender, EventArgs e)
        {
            _saveRequested = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_saveRequested)
            {
                if (_revertRequested)
                {
                    _settingsManager.ResetToDefaults();
                }

                _settingsManager.SetStartMaximized(chkStartMaximized.Checked);
                _settingsManager.SetOpenDashboardAtStartup(chkOpenDashboardAtStartup.Checked);
                _settingsManager.SetShowNavigationLoading(chkShowNavLoading.Checked);
                _settingsManager.SetShowExitPrompt(chkShowExitPrompt.Checked);
                _settingsManager.SetAutoStartEnabled(chkAutoStart.Checked);
                _settingsManager.SetMinimizeToTrayEnabled(chkMinimizeToTray.Checked);
                _settingsManager.SetShowShortcutClearCachePrompt(chkShowShortcutClearCachePrompt.Checked);
                _settingsManager.SetClearCacheOnExit(chkClearCacheOnExit.Checked);
                _settingsManager.SetRestoreLastVisitedPage(chkRestoreLastVisitedPage.Checked);
                _settingsManager.SetKeepDesktopShortcut(chkKeepDesktopShortcut.Checked);
                _settingsManager.SetNotifyNewContent(chkNotifyNewContent.Checked);
                _settingsManager.SetAutoSaveDownloadsWithoutPrompt(chkAutoSaveDownloads.Checked);
                _settingsManager.SetDefaultDownloadFolder(_selectedDownloadFolder);
                _settingsManager.SetDisableGpuAcceleration(chkDisableGpu.Checked);

                var selectedLayout = cmbLayoutMode.SelectedIndex switch
                {
                    1 => "tablet",
                    2 => "mobile",
                    _ => "desktop"
                };
                var oldLayout = _settingsManager.GetLayoutMode();
                _settingsManager.SetLayoutMode(selectedLayout);

                if (selectedLayout != oldLayout)
                {
                    _ = ApplyLayoutChangeAsync(selectedLayout);
                }

                DialogResult = DialogResult.OK;
            }

            base.OnFormClosing(e);
        }

        private async Task ApplyLayoutChangeAsync(string selectedLayout)
        {
            try
            {
                await _webViewController.UpdateUserAgentAsync(selectedLayout);
                _webViewController.Reload();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to apply layout change: {ex}");
            }
        }
    }
}

