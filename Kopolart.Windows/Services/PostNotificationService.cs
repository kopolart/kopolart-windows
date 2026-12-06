using Kopolart.Windows.Domain.Constants;
using Kopolart.Windows.Domain.Helpers;
using Kopolart.Windows.Domain.Models;
using Kopolart.Windows.UI.Helpers;
using Microsoft.Toolkit.Uwp.Notifications;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Kopolart.Windows.Services
{
    /// <summary>
    /// Builds and shows the "new post(s)" toast notification. Extracted from the form so the running
    /// app, the headless scheduled check and the hidden test action all produce identical output.
    /// </summary>
    public class PostNotificationService
    {
        /// <summary>How many post titles are listed inside a digest notification.</summary>
        private const int MaxDigestLines = 4;
        private const int MaxDescriptionLength = 120;
        private const int MaxThumbnailBytes = 2 * 1024 * 1024;

        private static readonly HttpClient ThumbnailHttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(5)
        };

        /// <summary>
        /// Formats the notification text for the given posts (newest first). Safe to call without
        /// showing anything, so the tray-balloon fallback can reuse the same wording.
        /// </summary>
        public PostNotificationContent CreateContent(IReadOnlyList<RssFeedItem> posts)
        {
            if (posts == null || posts.Count == 0)
                return new PostNotificationContent();

            var newest = posts[0];

            return new PostNotificationContent
            {
                Title = BuildTitle(posts),
                Body = BuildBody(posts),
                PrimaryUrl = newest.Link ?? string.Empty
            };
        }

        /// <summary>
        /// Shows the digest toast. <paramref name="appIsRunning"/> controls how the toast is opened:
        /// inside the app when it is alive, otherwise through the default browser via protocol activation.
        /// Returns false when the toast API is unavailable (caller may fall back to a tray balloon).
        /// </summary>
        public bool ShowDigest(IReadOnlyList<RssFeedItem> posts, bool appIsRunning)
        {
            if (posts == null || posts.Count == 0)
                return false;

            var content = CreateContent(posts);
            if (string.IsNullOrWhiteSpace(content.PrimaryUrl))
                return false;

            try
            {
                var builder = new ToastContentBuilder()
                    .AddText(content.Title)
                    .AddText(content.Body);

                if (appIsRunning)
                {
                    builder
                        .AddArgument("action", "open_post")
                        .AddArgument("url", content.PrimaryUrl);
                }
                else if (Uri.TryCreate(content.PrimaryUrl, UriKind.Absolute, out var primaryUri))
                {
                    builder.SetProtocolActivation(primaryUri);
                }

                string? imageUrl = posts.Select(p => p.ImageUrl).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u));
                if (!string.IsNullOrWhiteSpace(imageUrl))
                {
                    var localLogoUri = TryDownloadToastThumbnail(imageUrl);
                    if (localLogoUri != null)
                    {
                        try
                        {
                            builder.AddAppLogoOverride(localLogoUri, ToastGenericAppLogoCrop.Circle);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[PostNotificationService] Logo override skipped: {ex.Message}");
                        }
                    }
                }

                builder.AddButton(BuildOpenButton(posts, appIsRunning));
                builder.Show();
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PostNotificationService] Toast notification failed: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Shows a sample digest so the layout can be verified without waiting for a real post.
        /// </summary>
        public bool ShowTest(bool appIsRunning = true)
        {
            return ShowDigest(BuildTestPosts(), appIsRunning);
        }

        private static Uri? TryDownloadToastThumbnail(string imageUrl)
        {
            if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri))
                return null;

            if (uri.IsFile && File.Exists(uri.LocalPath))
                return uri;

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            try
            {
                string tempDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppConstants.Paths.AppDataFolderName,
                    "Temp");
                Directory.CreateDirectory(tempDir);

                PruneOldThumbnails(tempDir);

                byte[] urlHash = SHA256.HashData(Encoding.UTF8.GetBytes(imageUrl));
                string shortHash = Convert.ToHexString(urlHash)[..8].ToLowerInvariant();
                string localPath = Path.Combine(tempDir, $"toast_thumb_{shortHash}.jpg");

                if (File.Exists(localPath) && new FileInfo(localPath).Length > 0)
                {
                    return new Uri(localPath);
                }

                using var response = ThumbnailHttpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                    return null;

                if (response.Content.Headers.ContentLength is > MaxThumbnailBytes)
                    return null;

                byte[] bytes = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                if (bytes.Length == 0 || bytes.Length > MaxThumbnailBytes)
                    return null;

                File.WriteAllBytes(localPath, bytes);
                return new Uri(localPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PostNotificationService] Thumbnail download skipped: {ex.Message}");
                return null;
            }
        }

        private static void PruneOldThumbnails(string tempDir)
        {
            try
            {
                var cutoffUtc = DateTime.UtcNow.AddDays(-7);
                foreach (var file in Directory.EnumerateFiles(tempDir, "toast_thumb_*"))
                {
                    if (File.GetLastWriteTimeUtc(file) < cutoffUtc)
                    {
                        File.Delete(file);
                    }
                }
            }
            catch
            {
                // Best effort cache pruning
            }
        }

        private static ToastButton BuildOpenButton(IReadOnlyList<RssFeedItem> posts, bool appIsRunning)
        {
            // More than one post: the button opens the posts archive, otherwise the single post.
            string targetUrl = posts.Count > 1
                ? AppConstants.Urls.Posts
                : posts[0].Link;

            if (appIsRunning && Uri.TryCreate(targetUrl, UriKind.Absolute, out _))
            {
                return new ToastButton()
                    .SetContent(posts.Count > 1
                        ? TextManager.GetString("PostNotifAllNewPosts")
                        : TextManager.GetString("PostNotifOpenInApp"))
                    .AddArgument("action", "open_post")
                    .AddArgument("url", targetUrl);
            }

            // The app is not running, so activating an app argument would have nothing to handle it;
            // open the page in the default browser instead.
            var button = new ToastButton().SetContent(posts.Count > 1
                ? TextManager.GetString("PostNotifViewAllOnSite")
                : TextManager.GetString("PostNotifOpenInBrowser"));
            if (Uri.TryCreate(targetUrl, UriKind.Absolute, out var uri))
            {
                button.SetProtocolActivation(uri);
            }

            return button;
        }

        private static string BuildTitle(IReadOnlyList<RssFeedItem> posts)
        {
            if (posts.Count > 1)
            {
                return string.Format(
                    TextManager.GetString("PostNotifMultipleTitleFormat"),
                    PersianNumberHelper.ToPersianDigits(posts.Count.ToString()));
            }

            return string.IsNullOrWhiteSpace(posts[0].Title)
                ? TextManager.GetString("PostNotifSingleTitleFallback")
                : posts[0].Title;
        }

        private static string BuildBody(IReadOnlyList<RssFeedItem> posts)
        {
            if (posts.Count == 1)
            {
                string description = CleanText(posts[0].Description);
                if (string.IsNullOrWhiteSpace(description))
                    return TextManager.GetString("PostNotifBodyFallback");

                return description.Length > MaxDescriptionLength
                    ? description.Substring(0, MaxDescriptionLength - 3) + "..."
                    : description;
            }

            var lines = posts
                .Take(MaxDigestLines)
                .Select(p => $"• {CleanText(p.Title)}")
                .Where(line => line.Length > 2)
                .ToList();

            int hidden = posts.Count - lines.Count;
            if (hidden > 0)
            {
                lines.Add(string.Format(
                    TextManager.GetString("PostNotifMoreCountFormat"),
                    PersianNumberHelper.ToPersianDigits(hidden.ToString())));
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static string CleanText(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            string withoutTags = Regex.Replace(text, "<.*?>", string.Empty);
            return Regex.Replace(withoutTags, @"\s+", " ").Trim();
        }

        private static List<RssFeedItem> BuildTestPosts()
        {
            return new List<RssFeedItem>
            {
                new RssFeedItem
                {
                    Title = TextManager.GetString("PostNotifTestTitle1"),
                    Link = AppConstants.Urls.Posts,
                    Description = TextManager.GetString("PostNotifTestDesc1"),
                    Guid = "test-post-1"
                },
                new RssFeedItem
                {
                    Title = TextManager.GetString("PostNotifTestTitle2"),
                    Link = AppConstants.Urls.Posts,
                    Guid = "test-post-2"
                },
                new RssFeedItem
                {
                    Title = TextManager.GetString("PostNotifTestTitle3"),
                    Link = AppConstants.Urls.Posts,
                    Guid = "test-post-3"
                }
            };
        }
    }
}
