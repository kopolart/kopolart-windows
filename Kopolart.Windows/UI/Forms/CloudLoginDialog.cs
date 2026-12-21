using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Constants;
using Kopolart.Windows.Domain.Models;
using Kopolart.Windows.UI.Constants;
using Kopolart.Windows.UI.Helpers;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kopolart.Windows.UI.Forms
{
    public sealed class CloudLoginDialog : ThemedDialog
    {
        private readonly ICloudSyncService _cloudSyncService;
        private string _currentContact = string.Empty;
        private int _resendSeconds;
        private bool _isBusy;

        private readonly Label _lblTitle = new();
        private readonly Label _lblSubtitle = new();
        private readonly Label _lblSentTo = new();
        private readonly TextBox _txtContact = new();
        private readonly TextBox _txtCode = new();
        private readonly Button _btnSendOtp = new();
        private readonly Button _btnRegister = new();
        private readonly Button _btnVerify = new();
        private readonly Button _btnResend = new();
        private readonly Button _btnChangeContact = new();
        private readonly Label _lblStatus = new();
        private readonly System.Windows.Forms.Timer _resendTimer = new();

        public CloudVerifyResult? VerifyResult { get; private set; }

        public CloudLoginDialog(ICloudSyncService cloudSyncService, bool isDark) : base(isDark)
        {
            _cloudSyncService = cloudSyncService ?? throw new ArgumentNullException(nameof(cloudSyncService));

            InitializeComponent();
            FontManager.ApplyCustomFont(this);
            InitializeTheme();

            _resendTimer.Interval = 1000;
            _resendTimer.Tick += OnResendTimerTick;
        }

        private void InitializeComponent()
        {
            SuspendLayout();

            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = false;
            ClientSize = new Size(420, 310);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "ورود به حساب کاربری کپل‌آرت";

            _lblTitle.Text = "همگام‌سازی ابری کپل‌آرت";
            _lblTitle.Font = FontManager.CreateBlackFont(13F);
            _lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            _lblTitle.SetBounds(20, 18, 380, 30);

            _lblSubtitle.Text = "برای فعال‌سازی همگام‌سازی خودکار، شماره موبایل یا ایمیل حساب کپل‌آرت خود را وارد کنید.";
            _lblSubtitle.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            _lblSubtitle.TextAlign = ContentAlignment.MiddleCenter;
            _lblSubtitle.SetBounds(24, 52, 372, 42);

            // Step 1
            _txtContact.RightToLeft = RightToLeft.No;
            _txtContact.TextAlign = HorizontalAlignment.Center;
            _txtContact.PlaceholderText = "09123456789 یا example@email.com";
            _txtContact.Font = FontManager.CreateFont(10.5F, FontStyle.Bold);
            _txtContact.SetBounds(40, 108, 340, 32);

            _btnSendOtp.Text = "ارسال کد تایید ۴ رقمی";
            _btnSendOtp.FlatStyle = FlatStyle.Flat;
            _btnSendOtp.FlatAppearance.BorderSize = 0;
            _btnSendOtp.Cursor = Cursors.Hand;
            _btnSendOtp.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            _btnSendOtp.SetBounds(40, 152, 340, 38);
            _btnSendOtp.Click += async (_, _) => await SendOtpAsync();

            _btnRegister.Text = "حساب ندارید؟ ثبت‌نام در کپل‌آرت";
            _btnRegister.FlatStyle = FlatStyle.Flat;
            _btnRegister.FlatAppearance.BorderSize = 1;
            _btnRegister.Cursor = Cursors.Hand;
            _btnRegister.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            _btnRegister.SetBounds(40, 200, 340, 34);
            _btnRegister.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(AppConstants.Urls.UserRegister) { UseShellExecute = true }); }
                catch { }
            };

            // Step 2
            _lblSentTo.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);
            _lblSentTo.TextAlign = ContentAlignment.MiddleCenter;
            _lblSentTo.SetBounds(24, 92, 372, 22);
            _lblSentTo.Visible = false;

            _txtCode.RightToLeft = RightToLeft.No;
            _txtCode.TextAlign = HorizontalAlignment.Center;
            _txtCode.MaxLength = 4;
            _txtCode.PlaceholderText = "کد ۴ رقمی";
            _txtCode.Font = FontManager.CreateBlackFont(14F);
            _txtCode.SetBounds(110, 118, 200, 36);
            _txtCode.Visible = false;

            _btnVerify.Text = "ورود و فعال‌سازی همگام‌سازی";
            _btnVerify.FlatStyle = FlatStyle.Flat;
            _btnVerify.FlatAppearance.BorderSize = 0;
            _btnVerify.Cursor = Cursors.Hand;
            _btnVerify.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            _btnVerify.SetBounds(40, 166, 340, 38);
            _btnVerify.Visible = false;
            _btnVerify.Click += async (_, _) => await VerifyOtpAsync();

            _btnResend.Text = "ارسال مجدد کد";
            _btnResend.FlatStyle = FlatStyle.Flat;
            _btnResend.FlatAppearance.BorderSize = 1;
            _btnResend.Cursor = Cursors.Hand;
            _btnResend.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);
            _btnResend.SetBounds(215, 212, 165, 32);
            _btnResend.Visible = false;
            _btnResend.Click += async (_, _) =>
            {
                if (_resendSeconds <= 0)
                    await SendOtpAsync();
            };

            _btnChangeContact.Text = "تغییر شماره/ایمیل";
            _btnChangeContact.FlatStyle = FlatStyle.Flat;
            _btnChangeContact.FlatAppearance.BorderSize = 1;
            _btnChangeContact.Cursor = Cursors.Hand;
            _btnChangeContact.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);
            _btnChangeContact.SetBounds(40, 212, 165, 32);
            _btnChangeContact.Visible = false;
            _btnChangeContact.Click += (_, _) => ShowStepOne();

            _lblStatus.Font = FontManager.CreateFont(8.8F, FontStyle.Bold);
            _lblStatus.TextAlign = ContentAlignment.MiddleCenter;
            _lblStatus.SetBounds(24, 252, 372, 42);
            _lblStatus.Visible = false;

            Controls.AddRange(new Control[]
            {
                _lblTitle, _lblSubtitle,
                _txtContact, _btnSendOtp, _btnRegister,
                _lblSentTo, _txtCode, _btnVerify, _btnResend, _btnChangeContact,
                _lblStatus
            });

            AcceptButton = _btnSendOtp;
            ResumeLayout(false);
        }

        protected override void ApplyThemeColors(bool isDark)
        {
            if (isDark)
            {
                BackColor = UIConstants.DarkMode.BrandBackground;
                _lblTitle.ForeColor = UIConstants.DarkMode.ThemeColor;
                _lblSubtitle.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                _lblSentTo.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                _txtContact.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                _txtContact.ForeColor = Color.White;
                _txtCode.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                _txtCode.ForeColor = Color.White;
                _btnSendOtp.BackColor = UIConstants.DarkMode.ThemeColor;
                _btnSendOtp.ForeColor = Color.White;
                _btnVerify.BackColor = UIConstants.DarkMode.ThemeColor;
                _btnVerify.ForeColor = Color.White;
                _btnRegister.ForeColor = UIConstants.DarkMode.ThemeColor;
                _btnRegister.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                _btnResend.ForeColor = UIConstants.DarkMode.ThemeColor;
                _btnResend.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                _btnChangeContact.ForeColor = UIConstants.DarkMode.ThemeColor;
                _btnChangeContact.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
            }
            else
            {
                BackColor = Color.White;
                _lblTitle.ForeColor = Color.FromArgb(140, 86, 52);
                _lblSubtitle.ForeColor = Color.FromArgb(90, 80, 70);
                _lblSentTo.ForeColor = Color.FromArgb(100, 90, 80);
                _btnSendOtp.BackColor = Color.FromArgb(140, 86, 52);
                _btnSendOtp.ForeColor = Color.White;
                _btnVerify.BackColor = Color.FromArgb(140, 86, 52);
                _btnVerify.ForeColor = Color.White;
                _btnRegister.ForeColor = Color.FromArgb(120, 95, 68);
                _btnRegister.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
                _btnResend.ForeColor = Color.FromArgb(120, 95, 68);
                _btnResend.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
                _btnChangeContact.ForeColor = Color.FromArgb(120, 95, 68);
                _btnChangeContact.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
            }
        }

        private void ShowStepOne()
        {
            _resendTimer.Stop();
            _resendSeconds = 0;
            _txtContact.Visible = true;
            _btnSendOtp.Visible = true;
            _btnRegister.Visible = true;
            _lblSentTo.Visible = false;
            _txtCode.Visible = false;
            _btnVerify.Visible = false;
            _btnResend.Visible = false;
            _btnChangeContact.Visible = false;
            _lblStatus.Visible = false;
            _lblSubtitle.Text = "برای فعال‌سازی همگام‌سازی خودکار، شماره موبایل یا ایمیل حساب کپل‌آرت خود را وارد کنید.";
            AcceptButton = _btnSendOtp;
        }

        private void ShowStepTwo(string? maskedContact, int cooldownSeconds)
        {
            _txtContact.Visible = false;
            _btnSendOtp.Visible = false;
            _btnRegister.Visible = false;
            _lblSentTo.Visible = true;
            _txtCode.Visible = true;
            _txtCode.Text = string.Empty;
            _btnVerify.Visible = true;
            _btnResend.Visible = true;
            _btnChangeContact.Visible = true;
            _lblSubtitle.Text = "کد تایید ۴ رقمی ارسال‌شده به حساب خود را وارد کنید.";
            _lblSentTo.Text = string.IsNullOrWhiteSpace(maskedContact)
                ? "کد تایید ارسال شد."
                : $"کد تایید به {maskedContact} ارسال شد.";
            AcceptButton = _btnVerify;

            _resendSeconds = cooldownSeconds > 0 ? cooldownSeconds : 75;
            _btnResend.Enabled = false;
            _btnResend.Text = $"ارسال مجدد ({_resendSeconds})";
            _resendTimer.Start();
            _txtCode.Focus();
        }

        private void OnResendTimerTick(object? sender, EventArgs e)
        {
            _resendSeconds--;
            if (_resendSeconds <= 0)
            {
                _resendTimer.Stop();
                _btnResend.Text = "ارسال مجدد کد";
                _btnResend.Enabled = !_isBusy;
            }
            else
            {
                _btnResend.Text = $"ارسال مجدد ({_resendSeconds})";
            }
        }

        private async Task SendOtpAsync()
        {
            if (_isBusy) return;
            var contact = _txtContact.Visible ? _txtContact.Text.Trim() : _currentContact;
            if (string.IsNullOrWhiteSpace(contact))
            {
                ShowStatus("لطفاً شماره موبایل یا ایمیل خود را وارد کنید.", isError: true);
                return;
            }

            _currentContact = contact;
            SetBusy(true);
            try
            {
                var res = await _cloudSyncService.RequestOtpAsync(_currentContact);
                if (!res.Succeeded)
                {
                    if (res.Status == "cooldown" && res.RemainingSeconds > 0)
                        ShowStepTwo(res.MaskedContact, res.RemainingSeconds);

                    ShowStatus(res.Message ?? "ارسال کد تایید ناموفق بود.", isError: true);
                    return;
                }

                ShowStepTwo(res.MaskedContact, res.RemainingSeconds);
                ShowStatus("کد تایید با موفقیت ارسال شد.", isError: false);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task VerifyOtpAsync()
        {
            if (_isBusy) return;
            var code = _txtCode.Text.Trim();
            if (code.Length < 4)
            {
                ShowStatus("لطفاً کد تایید ۴ رقمی را کامل وارد کنید.", isError: true);
                return;
            }

            SetBusy(true);
            try
            {
                var res = await _cloudSyncService.VerifyOtpAsync(_currentContact, code);
                if (!res.Succeeded)
                {
                    ShowStatus(res.ErrorMessage ?? "کد تایید نامعتبر است.", isError: true);
                    return;
                }

                _resendTimer.Stop();
                VerifyResult = res;
                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            _btnSendOtp.Enabled = !busy;
            _btnVerify.Enabled = !busy;
            _btnResend.Enabled = !busy && _resendSeconds <= 0;
        }

        private void ShowStatus(string message, bool isError)
        {
            _lblStatus.Text = message;
            _lblStatus.ForeColor = isError
                ? Color.FromArgb(192, 57, 43)
                : Color.FromArgb(30, 126, 67);
            _lblStatus.Visible = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _resendTimer.Stop();
                _resendTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
