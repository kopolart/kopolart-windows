using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Constants;
using QRCoder;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace Kopolart.Windows.Infrastructure.Services
{
    public sealed class QrCodeService : IQrCodeService
    {
        public byte[] GeneratePngBytes(string url, int pixelsPerModule = 10)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                url = AppConstants.Urls.MainUrl;
            }

            using var generator = new QRCodeGenerator();
            using var qrData = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
            using var pngCode = new PngByteQRCode(qrData);
            return pngCode.GetGraphic(Math.Clamp(pixelsPerModule, 4, 20));
        }

        public string? DecodeFromImageFile(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            {
                return null;
            }

            using var rawBitmap = new Bitmap(imagePath);
            using var bitmap = rawBitmap.PixelFormat == PixelFormat.Format32bppArgb
                ? null
                : new Bitmap(rawBitmap.Width, rawBitmap.Height, PixelFormat.Format32bppArgb);

            Bitmap target = bitmap ?? rawBitmap;
            if (bitmap != null)
            {
                using var g = Graphics.FromImage(bitmap);
                g.DrawImage(rawBitmap, 0, 0, rawBitmap.Width, rawBitmap.Height);
            }

            var rect = new Rectangle(0, 0, target.Width, target.Height);
            var bmpData = target.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int byteCount = Math.Abs(bmpData.Stride) * target.Height;
                byte[] pixels = new byte[byteCount];
                Marshal.Copy(bmpData.Scan0, pixels, 0, byteCount);

                var source = new RGBLuminanceSource(
                    pixels,
                    target.Width,
                    target.Height,
                    RGBLuminanceSource.BitmapFormat.BGRA32);
                var binarizer = new HybridBinarizer(source);
                var binaryBitmap = new BinaryBitmap(binarizer);
                var reader = new QRCodeReader();
                Result? result = reader.decode(binaryBitmap);
                return result?.Text?.Trim();
            }
            catch
            {
                return null;
            }
            finally
            {
                target.UnlockBits(bmpData);
            }
        }

        public bool IsValidKopolArtTransferUrl(string? text, out string normalizedUrl)
        {
            normalizedUrl = string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string trimmed = text.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            {
                return false;
            }

            bool isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            bool isHttp = string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
            if (!isHttps && !isHttp)
            {
                return false;
            }

            string host = uri.Host;
            bool isKopolHost = string.Equals(host, AppConstants.Urls.Domain, StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(host, "www." + AppConstants.Urls.Domain, StringComparison.OrdinalIgnoreCase);

            if (!isKopolHost)
            {
                return false;
            }

            var builder = new UriBuilder(uri)
            {
                Scheme = Uri.UriSchemeHttps,
                Port = uri.IsDefaultPort ? -1 : uri.Port
            };
            normalizedUrl = builder.Uri.AbsoluteUri;
            return true;
        }
    }
}
