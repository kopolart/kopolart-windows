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

        // Step 1: Unified Sign-In / Sign-Up
        private readonly TextBox _txtContact = new();
        private readonly Button _btnSendOtp = new();
        private readonly Button _btnOpenRegister = new();

        // Step 1.5: Quick In-App Registration
        private readonly TextBox _txtRegName = new();
        private readonly TextBox _txtRegEmail = new();
        private readonly TextBox _txtRegPhone = new();
        private readonly CheckBox _chkAcceptTerms = new();
        private readonly LinkLabel _lnkTerms = new();
        private readonly Button _btnRegisterSubmit = new();
        private readonly Button _btnBackToLogin = new();

        // Step 2: 4-Digit OTP
        private readonly Label _lblSentTo = new();
        private readonly TextBox _txtCode = new();
        private readonly Button _btnVerify = new();
        private readonly Button _btnResend = new();
        private readonly Button _btnChangeContact = new();

        private readonly Label _lblStatus = new();
        private readonly System.Windows.Forms.Timer _resendTimer = new();

        public CloudVerifyResult? VerifyResult { get; private set; }

        public CloudLoginDialog(ICloudSyncService cloudSyncService, bool isDark, bool startOnRegister = false) : base(isDark)
        {
            _cloudSyncService = cloudSyncService ?? throw new ArgumentNullException(nameof(cloudSyncService));

            InitializeComponent();
            FontManager.ApplyCustomFont(this);
            InitializeTheme();

            _resendTimer.Interval = 1000;
            _resendTimer.Tick += OnResendTimerTick;

            if (startOnRegister)
            {
                ShowRegisterStep(null);
            }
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
            Text = "ورود و ثبت‌نام در کپل‌آرت";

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

            _btnSendOtp.Text = "ادامه و دریافت کد تایید";
            _btnSendOtp.FlatStyle = FlatStyle.Flat;
            _btnSendOtp.FlatAppearance.BorderSize = 0;
            _btnSendOtp.Cursor = Cursors.Hand;
            _btnSendOtp.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            _btnSendOtp.SetBounds(40, 152, 340, 38);
            _btnSendOtp.Click += async (_, _) => await SendOtpAsync();

            _btnOpenRegister.Text = "حساب ندارید؟ ثبت‌نام سریع";
            _btnOpenRegister.FlatStyle = FlatStyle.Flat;
            _btnOpenRegister.FlatAppearance.BorderSize = 1;
            _btnOpenRegister.Cursor = Cursors.Hand;
            _btnOpenRegister.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            _btnOpenRegister.SetBounds(40, 200, 340, 34);
            _btnOpenRegister.Click += (_, _) => ShowRegisterStep(_txtContact.Text);

            // Step 1.5: Quick Registration
            _txtRegName.TextAlign = HorizontalAlignment.Center;
            _txtRegName.MaxLength = 75;
            _txtRegName.PlaceholderText = "نام و نام خانوادگی (فارسی)";
            _txtRegName.Font = FontManager.CreateFont(10F, FontStyle.Bold);
            _txtRegName.SetBounds(40, 102, 340, 32);
            _txtRegName.Visible = false;

            _txtRegEmail.RightToLeft = RightToLeft.No;
            _txtRegEmail.TextAlign = HorizontalAlignment.Center;
            _txtRegEmail.MaxLength = 100;
            _txtRegEmail.PlaceholderText = "ایمیل (example@email.com)";
            _txtRegEmail.Font = FontManager.CreateFont(10F, FontStyle.Bold);
            _txtRegEmail.SetBounds(40, 144, 340, 32);
            _txtRegEmail.Visible = false;

            _txtRegPhone.RightToLeft = RightToLeft.No;
            _txtRegPhone.TextAlign = HorizontalAlignment.Center;
            _txtRegPhone.MaxLength = 15;
            _txtRegPhone.PlaceholderText = "شماره موبایل (09...)";
            _txtRegPhone.Font = FontManager.CreateFont(10F, FontStyle.Bold);
            _txtRegPhone.SetBounds(40, 186, 340, 32);
            _txtRegPhone.Visible = false;

            _chkAcceptTerms.Text = "قوانین و مقررات کپل‌آرت را می‌پذیرم";
            _chkAcceptTerms.AutoSize = true;
            _chkAcceptTerms.Font = FontManager.CreateFont(8.8F, FontStyle.Regular);
            _chkAcceptTerms.Location = new Point(170, 228);
            _chkAcceptTerms.Visible = false;

            _lnkTerms.Text = "مشاهده قوانین";
            _lnkTerms.AutoSize = true;
            _lnkTerms.Font = FontManager.CreateFont(8.6F, FontStyle.Bold);
            _lnkTerms.Location = new Point(40, 230);
            _lnkTerms.Visible = false;
            _lnkTerms.LinkClicked += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(AppConstants.Urls.Terms) { UseShellExecute = true }); }
                catch { }
            };

            _btnRegisterSubmit.Text = "ساخت حساب و ارسال کد تایید";
            _btnRegisterSubmit.FlatStyle = FlatStyle.Flat;
            _btnRegisterSubmit.FlatAppearance.BorderSize = 0;
            _btnRegisterSubmit.Cursor = Cursors.Hand;
            _btnRegisterSubmit.Font = FontManager.CreateFont(9.5F, FontStyle.Bold);
            _btnRegisterSubmit.SetBounds(40, 260, 340, 38);
            _btnRegisterSubmit.Visible = false;
            _btnRegisterSubmit.Click += async (_, _) => await RegisterSubmitAsync();

            _btnBackToLogin.Text = "بازگشت به ورود";
            _btnBackToLogin.FlatStyle = FlatStyle.Flat;
            _btnBackToLogin.FlatAppearance.BorderSize = 1;
            _btnBackToLogin.Cursor = Cursors.Hand;
            _btnBackToLogin.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            _btnBackToLogin.SetBounds(40, 306, 340, 34);
            _btnBackToLogin.Visible = false;
            _btnBackToLogin.Click += (_, _) => ShowStepOne();

            // Step 2: OTP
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
                _txtContact, _btnSendOtp, _btnOpenRegister,
                _txtRegName, _txtRegEmail, _txtRegPhone, _chkAcceptTerms, _lnkTerms, _btnRegisterSubmit, _btnBackToLogin,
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
                _chkAcceptTerms.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                _lnkTerms.LinkColor = UIConstants.DarkMode.ThemeColor;

                foreach (var tb in new[] { _txtContact, _txtCode, _txtRegName, _txtRegEmail, _txtRegPhone })
                {
                    tb.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                    tb.ForeColor = Color.White;
                }

                foreach (var btn in new[] { _btnSendOtp, _btnRegisterSubmit, _btnVerify })
                {
                    btn.BackColor = UIConstants.DarkMode.ThemeColor;
                    btn.ForeColor = Color.White;
                }

                foreach (var btn in new[] { _btnOpenRegister, _btnBackToLogin, _btnResend, _btnChangeContact })
                {
                    btn.ForeColor = UIConstants.DarkMode.ThemeColor;
                    btn.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
                }
            }
            else
            {
                BackColor = Color.White;
                _lblTitle.ForeColor = Color.FromArgb(140, 86, 52);
                _lblSubtitle.ForeColor = Color.FromArgb(90, 80, 70);
                _lblSentTo.ForeColor = Color.FromArgb(100, 90, 80);
                _chkAcceptTerms.ForeColor = Color.FromArgb(60, 50, 42);
                _lnkTerms.LinkColor = Color.FromArgb(140, 86, 52);

                foreach (var tb in new[] { _txtContact, _txtCode, _txtRegName, _txtRegEmail, _txtRegPhone })
                {
                    tb.BackColor = Color.White;
                    tb.ForeColor = Color.FromArgb(30, 30, 30);
                }

                foreach (var btn in new[] { _btnSendOtp, _btnRegisterSubmit, _btnVerify })
                {
                    btn.BackColor = Color.FromArgb(140, 86, 52);
                    btn.ForeColor = Color.White;
                }

                foreach (var btn in new[] { _btnOpenRegister, _btnBackToLogin, _btnResend, _btnChangeContact })
                {
                    btn.ForeColor = Color.FromArgb(120, 95, 68);
                    btn.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
                }
            }
        }

        private void SetPanelsVisible(bool stepOne, bool stepRegister, bool stepOtp)
        {
            _txtContact.Visible = stepOne;
            _btnSendOtp.Visible = stepOne;
            _btnOpenRegister.Visible = stepOne;

            _txtRegName.Visible = stepRegister;
            _txtRegEmail.Visible = stepRegister;
            _txtRegPhone.Visible = stepRegister;
            _chkAcceptTerms.Visible = stepRegister;
            _lnkTerms.Visible = stepRegister;
            _btnRegisterSubmit.Visible = stepRegister;
            _btnBackToLogin.Visible = stepRegister;

            _lblSentTo.Visible = stepOtp;
            _txtCode.Visible = stepOtp;
            _btnVerify.Visible = stepOtp;
            _btnResend.Visible = stepOtp;
            _btnChangeContact.Visible = stepOtp;
        }

        private void ShowStepOne()
        {
            _resendTimer.Stop();
            _resendSeconds = 0;
            ClientSize = new Size(420, 310);
            _lblStatus.SetBounds(24, 252, 372, 42);
            _lblStatus.Visible = false;

            SetPanelsVisible(stepOne: true, stepRegister: false, stepOtp: false);
            _lblTitle.Text = "همگام‌سازی ابری کپل‌آرت";
            _lblSubtitle.Text = "برای فعال‌سازی همگام‌سازی خودکار، شماره موبایل یا ایمیل حساب کپل‌آرت خود را وارد کنید.";
            AcceptButton = _btnSendOtp;
        }

        private void ShowRegisterStep(string? prefillContact, string? hintMessage = null)
        {
            _resendTimer.Stop();
            _resendSeconds = 0;
            ClientSize = new Size(420, 405);
            _lblStatus.SetBounds(24, 348, 372, 44);

            SetPanelsVisible(stepOne: false, stepRegister: true, stepOtp: false);
            _lblTitle.Text = "ثبت‌نام سریع در کپل‌آرت";
            _lblSubtitle.Text = "کد تأیید از طریق پیامک سریع به شماره موبایل شما ارسال می‌شود.";

            var clean = (prefillContact ?? string.Empty).Trim();
            if (clean.Contains('@'))
            {
                _txtRegEmail.Text = clean;
            }
            else if (!string.IsNullOrEmpty(clean))
            {
                _txtRegPhone.Text = clean;
            }

            if (!string.IsNullOrWhiteSpace(hintMessage))
                ShowStatus(hintMessage, isError: false);
            else
                _lblStatus.Visible = false;

            AcceptButton = _btnRegisterSubmit;
            _txtRegName.Focus();
        }

        private void ShowStepTwo(string? maskedContact, int cooldownSeconds)
        {
            ClientSize = new Size(420, 310);
            _lblStatus.SetBounds(24, 252, 372, 42);

            SetPanelsVisible(stepOne: false, stepRegister: false, stepOtp: true);
            _txtCode.Text = string.Empty;
            _lblTitle.Text = "تایید کد ۴ رقمی";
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

        private static readonly System.Text.RegularExpressions.Regex PersianNameRegex = new(@"^[\u0621-\u0629\u062A-\u063A\u0641-\u064A\u067E\u0686\u0698\u06AF\u06A9\u06CC\u200C\u200F ]+$", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex PhoneRegex = new(@"^09\d{9}$", System.Text.RegularExpressions.RegexOptions.Compiled);

        private async Task SendOtpAsync()
        {
            if (_isBusy) return;
            var contact = _txtContact.Visible ? NormalizeDigits(_txtContact.Text).Trim() : _currentContact;
            if (string.IsNullOrWhiteSpace(contact) || (!EmailRegex.IsMatch(contact) && !PhoneRegex.IsMatch(contact)))
            {
                ShowStatus("لطفاً شماره موبایل معتبر (با 09) یا ایمیل صحیح وارد کنید.", isError: true);
                return;
            }

            _currentContact = contact;
            SetBusy(true);
            try
            {
                var res = await _cloudSyncService.RequestOtpAsync(_currentContact);
                if (!res.Succeeded)
                {
                    if (res.Status == "not_found")
                    {
                        ShowRegisterStep(_currentContact, "حسابی با این مشخصات پیدا نشد؛ در چند ثانیه ثبت‌نام کنید:");
                        return;
                    }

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

        private async Task RegisterSubmitAsync()
        {
            if (_isBusy) return;

            var name = NormalizePersianName(_txtRegName.Text);
            var email = _txtRegEmail.Text.Trim().ToLowerInvariant();
            var phone = NormalizeDigits(_txtRegPhone.Text).Replace(" ", string.Empty).Replace("-", string.Empty).Trim();

            if (name.Length is < 3 or > 75 || !PersianNameRegex.IsMatch(name))
            {
                ShowStatus("لطفاً نام و نام خانوادگی را با حروف فارسی (حداقل ۳ کاراکتر) وارد کنید.", isError: true);
                return;
            }

            if (string.IsNullOrWhiteSpace(email) || email.Length > 100 || !EmailRegex.IsMatch(email))
            {
                ShowStatus("لطفاً یک ایمیل معتبر وارد کنید.", isError: true);
                return;
            }

            if (string.IsNullOrEmpty(phone) || !PhoneRegex.IsMatch(phone))
            {
                ShowStatus("وارد کردن شماره موبایل معتبر (۱۱ رقم و با 09) الزامی است.", isError: true);
                return;
            }

            if (!_chkAcceptTerms.Checked)
            {
                ShowStatus("پذیرفتن قوانین و مقررات کپل‌آرت الزامی است.", isError: true);
                return;
            }

            SetBusy(true);
            try
            {
                var res = await _cloudSyncService.RegisterAsync(name, email, phone, true);
                if (!res.Succeeded)
                {
                    if (res.Status == "cooldown" && res.RemainingSeconds > 0 && !string.IsNullOrWhiteSpace(res.MaskedContact))
                    {
                        _currentContact = phone;
                        ShowStepTwo(res.MaskedContact, res.RemainingSeconds);
                        ShowStatus(res.Message ?? "لطفاً کد ارسال‌شده را وارد کنید.", isError: true);
                        return;
                    }

                    if (res.Status == "exists")
                    {
                        _txtContact.Text = phone;
                        ShowStepOne();
                        ShowStatus(res.Message ?? "این حساب قبلاً ثبت شده است. مستقیم با کد تایید وارد شوید.", isError: true);
                        return;
                    }

                    ShowStatus(res.Message ?? "ثبت‌نام انجام نشد.", isError: true);
                    return;
                }

                _currentContact = phone;
                ShowStepTwo(res.MaskedContact, res.RemainingSeconds);
                ShowStatus(res.Message ?? "حساب شما ساخته شد و کد تایید ارسال گردید.", isError: false);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task VerifyOtpAsync()
        {
            if (_isBusy) return;
            var code = NormalizeDigits(_txtCode.Text).Trim();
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
            _btnRegisterSubmit.Enabled = !busy;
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

        private static string NormalizeDigits(string? input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;

            return input
                .Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3').Replace('۴', '4')
                .Replace('۵', '5').Replace('۶', '6').Replace('۷', '7').Replace('۸', '8').Replace('۹', '9')
                .Replace('٠', '0').Replace('١', '1').Replace('٢', '2').Replace('٣', '3').Replace('٤', '4')
                .Replace('٥', '5').Replace('٦', '6').Replace('٧', '7').Replace('٨', '8').Replace('٩', '9');
        }

        private static string NormalizePersianName(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var normalized = input
                .Replace('ي', 'ی')
                .Replace('ك', 'ک')
                .Replace('ة', 'ه')
                .Trim();

            while (normalized.Contains("  ", StringComparison.Ordinal))
            {
                normalized = normalized.Replace("  ", " ", StringComparison.Ordinal);
            }

            return normalized;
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
