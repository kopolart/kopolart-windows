using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Constants;
using Kopolart.Windows.UI.Constants;
using Kopolart.Windows.UI.Helpers;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Kopolart.Windows.UI.Forms
{
    public class QrTransferDialog : ThemedDialog
    {
        private readonly IQrCodeService _qrService;
        private readonly string _currentUrl;
        private readonly Action<string> _onOpenUrl;
        private bool _showingSendTab = true;
        private Bitmap? _qrBitmap;

        private Button btnTabSend = null!;
        private Button btnTabReceive = null!;
        private Panel pnlSend = null!;
        private Panel pnlReceive = null!;
        private Panel pnlQrWhiteFrame = null!;
        private PictureBox picQr = null!;
        private TextBox txtSendUrl = null!;
        private Button btnCopyLink = null!;
        private Label lblSendHint = null!;

        private Label lblReceivePrompt = null!;
        private TextBox txtReceiveUrl = null!;
        private Button btnOpenUrl = null!;
        private Button btnPickQrImage = null!;
        private Button btnClose = null!;

        public QrTransferDialog(
            IQrCodeService qrService,
            string currentUrl,
            bool isDark,
            Action<string> onOpenUrl)
            : base(isDark)
        {
            _qrService = qrService ?? throw new ArgumentNullException(nameof(qrService));
            _currentUrl = string.IsNullOrWhiteSpace(currentUrl) ? AppConstants.Urls.MainUrl : currentUrl;
            _onOpenUrl = onOpenUrl ?? throw new ArgumentNullException(nameof(onOpenUrl));

            InitializeComponent();
            FontManager.ApplyCustomFont(this);
            GenerateQrCodeImage();
            InitializeTheme();
            SwitchTab(sendTab: true);
        }

        private void InitializeComponent()
        {
            btnTabSend = new Button();
            btnTabReceive = new Button();
            pnlSend = new Panel();
            pnlReceive = new Panel();
            pnlQrWhiteFrame = new Panel();
            picQr = new PictureBox();
            txtSendUrl = new TextBox();
            btnCopyLink = new Button();
            lblSendHint = new Label();
            lblReceivePrompt = new Label();
            txtReceiveUrl = new TextBox();
            btnOpenUrl = new Button();
            btnPickQrImage = new Button();
            btnClose = new Button();

            SuspendLayout();

            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = false;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(460, 445);
            MinimumSize = new Size(460, 445);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = TextManager.GetString("QrTransferTitle");

            btnTabSend.Text = TextManager.GetString("QrSendTab");
            btnTabSend.Location = new Point(235, 16);
            btnTabSend.Size = new Size(205, 34);
            btnTabSend.FlatStyle = FlatStyle.Flat;
            btnTabSend.FlatAppearance.BorderSize = 1;
            btnTabSend.Cursor = Cursors.Hand;
            btnTabSend.Font = FontManager.CreateFont(9F, FontStyle.Bold);
            btnTabSend.Click += (s, e) => SwitchTab(sendTab: true);

            btnTabReceive.Text = TextManager.GetString("QrReceiveTab");
            btnTabReceive.Location = new Point(20, 16);
            btnTabReceive.Size = new Size(205, 34);
            btnTabReceive.FlatStyle = FlatStyle.Flat;
            btnTabReceive.FlatAppearance.BorderSize = 1;
            btnTabReceive.Cursor = Cursors.Hand;
            btnTabReceive.Font = FontManager.CreateFont(9F, FontStyle.Bold);
            btnTabReceive.Click += (s, e) => SwitchTab(sendTab: false);

            // Send Panel
            pnlSend.Location = new Point(20, 62);
            pnlSend.Size = new Size(420, 322);

            // White quiet-zone padding so dark mode never hurts QR scanning
            pnlQrWhiteFrame.BackColor = Color.White;
            pnlQrWhiteFrame.Location = new Point(100, 8);
            pnlQrWhiteFrame.Size = new Size(220, 220);
            pnlQrWhiteFrame.Padding = new Padding(10);

            picQr.Dock = DockStyle.Fill;
            picQr.SizeMode = PictureBoxSizeMode.Zoom;
            picQr.BackColor = Color.White;
            pnlQrWhiteFrame.Controls.Add(picQr);

            txtSendUrl.Location = new Point(110, 238);
            txtSendUrl.Size = new Size(300, 28);
            txtSendUrl.ReadOnly = true;
            txtSendUrl.RightToLeft = RightToLeft.No;
            txtSendUrl.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);
            txtSendUrl.Text = _currentUrl;

            btnCopyLink.Text = TextManager.GetString("QrCopyLink");
            btnCopyLink.Location = new Point(10, 237);
            btnCopyLink.Size = new Size(92, 28);
            btnCopyLink.FlatStyle = FlatStyle.Flat;
            btnCopyLink.FlatAppearance.BorderSize = 0;
            btnCopyLink.Cursor = Cursors.Hand;
            btnCopyLink.Font = FontManager.CreateFont(8.5F, FontStyle.Bold);
            btnCopyLink.Click += (s, e) =>
            {
                Clipboard.SetText(_currentUrl);
                CustomMessageBox.Show(this, TextManager.GetString("QrLinkCopied"), TextManager.GetString("Success"), MessageBoxButtons.OK, MessageBoxIcon.Information, IsDark);
            };

            lblSendHint.Text = TextManager.GetString("QrSendHint");
            lblSendHint.Location = new Point(10, 273);
            lblSendHint.Size = new Size(400, 42);
            lblSendHint.TextAlign = ContentAlignment.TopCenter;
            lblSendHint.Font = FontManager.CreateFont(8.5F, FontStyle.Regular);

            pnlSend.Controls.AddRange(new Control[] { pnlQrWhiteFrame, txtSendUrl, btnCopyLink, lblSendHint });

            // Receive Panel
            pnlReceive.Location = new Point(20, 62);
            pnlReceive.Size = new Size(420, 322);

            lblReceivePrompt.Text = TextManager.GetString("QrReceiveLabel");
            lblReceivePrompt.Location = new Point(10, 28);
            lblReceivePrompt.Size = new Size(400, 40);
            lblReceivePrompt.TextAlign = ContentAlignment.MiddleRight;
            lblReceivePrompt.Font = FontManager.CreateFont(9F, FontStyle.Regular);

            txtReceiveUrl.Location = new Point(110, 82);
            txtReceiveUrl.Size = new Size(300, 30);
            txtReceiveUrl.RightToLeft = RightToLeft.No;
            txtReceiveUrl.PlaceholderText = "https://kopolart.ir/...";
            txtReceiveUrl.Font = FontManager.CreateFont(9F, FontStyle.Regular);

            btnOpenUrl.Text = TextManager.GetString("QrOpenUrl");
            btnOpenUrl.Location = new Point(10, 81);
            btnOpenUrl.Size = new Size(92, 30);
            btnOpenUrl.FlatStyle = FlatStyle.Flat;
            btnOpenUrl.FlatAppearance.BorderSize = 0;
            btnOpenUrl.Cursor = Cursors.Hand;
            btnOpenUrl.Font = FontManager.CreateFont(9F, FontStyle.Bold);
            btnOpenUrl.Click += (s, e) => TryOpenTransferredUrl(txtReceiveUrl.Text);

            btnPickQrImage.Text = TextManager.GetString("QrPickImage");
            btnPickQrImage.Location = new Point(110, 134);
            btnPickQrImage.Size = new Size(200, 36);
            btnPickQrImage.FlatStyle = FlatStyle.Flat;
            btnPickQrImage.FlatAppearance.BorderSize = 1;
            btnPickQrImage.Cursor = Cursors.Hand;
            btnPickQrImage.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnPickQrImage.Click += BtnPickQrImage_Click;

            pnlReceive.Controls.AddRange(new Control[] { lblReceivePrompt, txtReceiveUrl, btnOpenUrl, btnPickQrImage });

            btnClose.Text = TextManager.GetString("Close");
            btnClose.Location = new Point(20, 396);
            btnClose.Size = new Size(110, 34);
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 1;
            btnClose.Cursor = Cursors.Hand;
            btnClose.Font = FontManager.CreateFont(9F, FontStyle.Regular);
            btnClose.Click += (s, e) => Close();

            Controls.AddRange(new Control[] { btnTabSend, btnTabReceive, pnlSend, pnlReceive, btnClose });
            ResumeLayout(false);
        }

        private void GenerateQrCodeImage()
        {
            byte[] pngBytes = _qrService.GeneratePngBytes(_currentUrl, pixelsPerModule: 10);
            using var ms = new MemoryStream(pngBytes);
            using var tmp = new Bitmap(ms);
            _qrBitmap = new Bitmap(tmp);
            picQr.Image = _qrBitmap;
        }

        private void SwitchTab(bool sendTab)
        {
            _showingSendTab = sendTab;
            pnlSend.Visible = sendTab;
            pnlReceive.Visible = !sendTab;
            ApplyThemeColors(IsDark);
        }

        private void BtnPickQrImage_Click(object? sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK)
                return;

            string? decoded = _qrService.DecodeFromImageFile(ofd.FileName);
            if (string.IsNullOrWhiteSpace(decoded))
            {
                CustomMessageBox.Show(this, TextManager.GetString("QrDecodeFailed"), TextManager.GetString("Warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning, IsDark);
                return;
            }

            txtReceiveUrl.Text = decoded;
            TryOpenTransferredUrl(decoded);
        }

        private void TryOpenTransferredUrl(string? candidate)
        {
            if (!_qrService.IsValidKopolArtTransferUrl(candidate, out string normalizedUrl))
            {
                CustomMessageBox.Show(this, TextManager.GetString("QrInvalidUrl"), TextManager.GetString("Warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning, IsDark);
                return;
            }

            _onOpenUrl(normalizedUrl);
            Close();
        }

        protected override void ApplyThemeColors(bool isDark)
        {
            if (isDark)
            {
                BackColor = UIConstants.DarkMode.BrandBackground;
                pnlSend.BackColor = BackColor;
                pnlReceive.BackColor = BackColor;
                lblSendHint.ForeColor = Color.FromArgb(190, 190, 195);
                lblReceivePrompt.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                txtSendUrl.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                txtSendUrl.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                txtReceiveUrl.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                txtReceiveUrl.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                btnCopyLink.BackColor = UIConstants.DarkMode.ThemeColor;
                btnCopyLink.ForeColor = Color.White;
                btnOpenUrl.BackColor = UIConstants.DarkMode.ThemeColor;
                btnOpenUrl.ForeColor = Color.White;
                btnPickQrImage.BackColor = UIConstants.DarkMode.CardBackgroundDark;
                btnPickQrImage.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                btnPickQrImage.FlatAppearance.BorderColor = Color.FromArgb(90, 90, 96);
                btnClose.ForeColor = UIConstants.DarkMode.MenuStripForeColor;
                btnClose.FlatAppearance.BorderColor = Color.FromArgb(90, 90, 96);

                ApplyTabStyle(btnTabSend, _showingSendTab, isDark: true);
                ApplyTabStyle(btnTabReceive, !_showingSendTab, isDark: true);
            }
            else
            {
                BackColor = Color.White;
                pnlSend.BackColor = BackColor;
                pnlReceive.BackColor = BackColor;
                lblSendHint.ForeColor = Color.FromArgb(100, 90, 80);
                lblReceivePrompt.ForeColor = Color.FromArgb(74, 59, 42);
                txtSendUrl.BackColor = Color.FromArgb(248, 246, 243);
                txtSendUrl.ForeColor = Color.FromArgb(40, 40, 40);
                txtReceiveUrl.BackColor = Color.White;
                txtReceiveUrl.ForeColor = Color.Black;
                btnCopyLink.BackColor = UIConstants.ThemeColor;
                btnCopyLink.ForeColor = Color.FromArgb(74, 59, 42);
                btnOpenUrl.BackColor = UIConstants.ThemeColor;
                btnOpenUrl.ForeColor = Color.FromArgb(74, 59, 42);
                btnPickQrImage.BackColor = Color.White;
                btnPickQrImage.ForeColor = Color.FromArgb(74, 59, 42);
                btnPickQrImage.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);
                btnClose.ForeColor = Color.FromArgb(74, 59, 42);
                btnClose.FlatAppearance.BorderColor = Color.FromArgb(180, 160, 140);

                ApplyTabStyle(btnTabSend, _showingSendTab, isDark: false);
                ApplyTabStyle(btnTabReceive, !_showingSendTab, isDark: false);
            }
        }

        private static void ApplyTabStyle(Button btn, bool active, bool isDark)
        {
            if (isDark)
            {
                btn.BackColor = active ? UIConstants.DarkMode.ThemeColor : UIConstants.DarkMode.CardBackgroundDark;
                btn.ForeColor = active ? Color.White : UIConstants.DarkMode.MenuStripForeColor;
                btn.FlatAppearance.BorderColor = active ? UIConstants.DarkMode.ThemeColor : Color.FromArgb(80, 80, 86);
            }
            else
            {
                btn.BackColor = active ? UIConstants.ThemeColor : Color.FromArgb(245, 242, 238);
                btn.ForeColor = Color.FromArgb(74, 59, 42);
                btn.FlatAppearance.BorderColor = active ? UIConstants.ThemeColor : Color.FromArgb(205, 195, 180);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                picQr.Image = null;
                _qrBitmap?.Dispose();
                _qrBitmap = null;
            }
            base.Dispose(disposing);
        }
    }
}
