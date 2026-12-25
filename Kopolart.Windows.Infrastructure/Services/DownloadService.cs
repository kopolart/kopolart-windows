using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Models;
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Kopolart.Windows.Infrastructure.Services
{
    public class DownloadService(IHttpClientFactory httpClientFactory) : IDownloadService
    {
        private static readonly TimeSpan InactivityTimeout = TimeSpan.FromSeconds(60);

        private readonly HttpClient _httpClient = httpClientFactory?.CreateClient("DownloadClient")
            ?? new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        /// <summary>
        /// Streams the response directly to disk and reports progress when requested.
        /// Uses an infinite overall timeout with a per-read inactivity timeout so slow
        /// connections do not abort at 30s, and cleans up partial files on failure/cancel.
        /// </summary>
        private static bool IsTrustedDownloadUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return false;

            var host = uri.Host.TrimEnd('.');
            return host.Equals("kopolart.ir", StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(".kopolart.ir", StringComparison.OrdinalIgnoreCase);
        }

        public async Task DownloadFileAsync(
            string url,
            string outputPath,
            IProgress<DownloadProgressReport>? progress = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                if (!IsTrustedDownloadUrl(url))
                {
                    throw new InvalidOperationException("Untrusted update download URL blocked.");
                }

                var currentUrl = url;
                HttpResponseMessage? response = null;
                for (int hop = 0; hop <= 5; hop++)
                {
                    if (!IsTrustedDownloadUrl(currentUrl))
                    {
                        throw new InvalidOperationException("Untrusted redirect URL blocked.");
                    }

                    response = await _httpClient.GetAsync(currentUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                    if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && response.Headers.Location != null)
                    {
                        var nextUri = response.Headers.Location.IsAbsoluteUri
                            ? response.Headers.Location
                            : new Uri(new Uri(currentUrl), response.Headers.Location);
                        response.Dispose();
                        response = null;
                        currentUrl = nextUri.AbsoluteUri;
                        continue;
                    }
                    break;
                }

                if (response == null)
                {
                    throw new InvalidOperationException("Too many redirects while downloading update.");
                }

                using var finalResponse = response;
                finalResponse.EnsureSuccessStatusCode();

                var totalBytes = finalResponse.Content.Headers.ContentLength;
                await using var source = await finalResponse.Content.ReadAsStreamAsync(cancellationToken);
                await using var file = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);

                var buffer = new byte[81920]; // 80 KB buffer for efficient I/O
                long totalRead = 0;

                while (true)
                {
                    using var inactivityCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    inactivityCts.CancelAfter(InactivityTimeout);

                    int read = await source.ReadAsync(buffer, inactivityCts.Token);
                    if (read <= 0)
                    {
                        break;
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    totalRead += read;

                    if (progress != null)
                    {
                        int percent = totalBytes.HasValue && totalBytes.Value > 0
                            ? Math.Clamp((int)((double)totalRead / totalBytes.Value * 100), 0, 100)
                            : 0;

                        progress.Report(new DownloadProgressReport(totalRead, totalBytes, percent));
                    }
                }
            }
            catch
            {
                try
                {
                    if (File.Exists(outputPath))
                    {
                        File.Delete(outputPath);
                    }
                }
                catch
                {
                    // Best-effort cleanup of partial file
                }

                throw;
            }
        }
    }
}

