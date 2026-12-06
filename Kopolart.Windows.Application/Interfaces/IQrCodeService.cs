namespace Kopolart.Windows.Application.Interfaces
{
    public interface IQrCodeService
    {
        byte[] GeneratePngBytes(string url, int pixelsPerModule = 10);
        string? DecodeFromImageFile(string imagePath);
        bool IsValidKopolArtTransferUrl(string? text, out string normalizedUrl);
    }
}
