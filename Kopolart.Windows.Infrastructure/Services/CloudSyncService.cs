using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Constants;
using Kopolart.Windows.Domain.Models;
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Kopolart.Windows.Infrastructure.Services
{
    public sealed class CloudSyncService : ICloudSyncService, IDisposable
    {
        private const string AppKey = "kopolart-windows";
        private const int NudgeIntervalDays = 7;
        private const int NudgeMinSessions = 3;
        private static readonly TimeSpan AutoSyncDebounce = TimeSpan.FromSeconds(20);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IDataBackupService _backupService;
        private readonly string _authFilePath;
        private readonly SemaphoreSlim _syncLock = new(1, 1);
        private readonly object _debounceLock = new();
        private CancellationTokenSource? _debounceCts;
        private bool _disposed;
        private CloudAuthLocalState _state;
        private bool _isApplyingRemote;
        private int _lastWebSsoAttemptUserId;
        private int _lastWebAdoptAttemptUserId;
        private bool _isAdoptingWebSession;

        public bool IsSignedIn => !string.IsNullOrEmpty(_state.AccessToken);
        public bool AutoSyncEnabled => IsSignedIn && _state.AutoSyncEnabled;
        public string? AccountLabel => _state.AccountLabel;
        public int UserId => _state.UserId;
        public string? DisplayName => _state.DisplayName;
        public DateTime? LastSyncUtc => _state.LastSyncUtc;

        public event EventHandler? StateChanged;

        public CloudSyncService(IHttpClientFactory httpClientFactory, IDataBackupService backupService)
        {
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            _backupService = backupService ?? throw new ArgumentNullException(nameof(backupService));

            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppConstants.Paths.AppDataFolderName);
            Directory.CreateDirectory(folder);
            _authFilePath = Path.Combine(folder, "cloud_auth.dat");
            _state = LoadProtectedState();
        }

        private HttpClient CreateClient()
        {
            var client = _httpClientFactory.CreateClient("NoCookieClient");
            return client;
        }

        public async Task<CloudOtpRequestResult> RequestOtpAsync(string contact)
        {
            try
            {
                var client = CreateClient();
                var payload = JsonSerializer.Serialize(new AppAuthOtpRequest { Contact = contact?.Trim() ?? string.Empty }, JsonOptions);
                using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                using var response = await client.PostAsync(AppConstants.Urls.AppAuthRequestOtp, content).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var dto = TryDeserializeOtpResponse(body);

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return new CloudOtpRequestResult(false, "rate_limited", null, 0, dto?.Message ?? TryReadError(body) ?? "تعداد درخواست‌ها زیاد است. لطفاً چند دقیقه دیگر دوباره تلاش کنید.");
                }

                if (!response.IsSuccessStatusCode || dto == null)
                {
                    return new CloudOtpRequestResult(false, dto?.Status ?? "error", null, 0, dto?.Message ?? TryReadError(body) ?? "ارتباط با سرور کپل‌آرت برقرار نشد.");
                }

                bool ok = string.Equals(dto.Status, "ok", StringComparison.OrdinalIgnoreCase);
                return new CloudOtpRequestResult(ok, dto.Status, dto.MaskedContact, dto.RemainingSeconds, dto.Message);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] RequestOtp error: {ex.Message}");
                return new CloudOtpRequestResult(false, "error", null, 0, "خطا در ارتباط با اینترنت. اتصال خود را بررسی کنید.");
            }
        }

        public async Task<CloudOtpRequestResult> RegisterAsync(string name, string email, string? phoneNumber, bool acceptTerms)
        {
            try
            {
                var client = CreateClient();
                var payload = JsonSerializer.Serialize(new AppAuthRegisterRequest
                {
                    Name = name?.Trim() ?? string.Empty,
                    Email = email?.Trim().ToLowerInvariant() ?? string.Empty,
                    PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
                    AcceptTerms = acceptTerms
                }, JsonOptions);

                using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                using var response = await client.PostAsync(AppConstants.Urls.AppAuthRegister, content).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var dto = TryDeserializeOtpResponse(body);

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return new CloudOtpRequestResult(false, "rate_limited", null, 0, dto?.Message ?? TryReadError(body) ?? "تعداد تلاش‌های ثبت‌نام زیاد است. لطفاً چند دقیقه دیگر دوباره تلاش کنید.");
                }

                if (!response.IsSuccessStatusCode || dto == null)
                {
                    return new CloudOtpRequestResult(
                        false,
                        dto?.Status ?? "error",
                        null,
                        0,
                        dto?.Message ?? TryReadError(body) ?? "ثبت‌نام انجام نشد. لطفاً اطلاعات را بررسی کنید و دوباره تلاش کنید.");
                }

                bool ok = string.Equals(dto.Status, "ok", StringComparison.OrdinalIgnoreCase);
                return new CloudOtpRequestResult(ok, dto.Status, dto.MaskedContact, dto.RemainingSeconds, dto.Message);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] Register error: {ex.Message}");
                return new CloudOtpRequestResult(false, "error", null, 0, "خطا در ارتباط با اینترنت. اتصال خود را بررسی کنید.");
            }
        }

        public async Task<CloudVerifyResult> VerifyOtpAsync(string contact, string code)
        {
            try
            {
                var client = CreateClient();
                string deviceName = string.IsNullOrWhiteSpace(Environment.MachineName) ? "Windows PC" : Environment.MachineName;

                var payload = JsonSerializer.Serialize(new AppAuthVerifyRequest
                {
                    Contact = contact?.Trim() ?? string.Empty,
                    Code = code?.Trim() ?? string.Empty,
                    AppKey = AppKey,
                    DeviceName = deviceName
                }, JsonOptions);

                using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                using var response = await client.PostAsync(AppConstants.Urls.AppAuthVerifyOtp, content).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    return new CloudVerifyResult(false, false, null, null, TryReadError(body) ?? "کد تایید نامعتبر یا منقضی شده است.");
                }

                var dto = JsonSerializer.Deserialize<AppAuthVerifyResponse>(body, JsonOptions);
                if (dto == null || string.IsNullOrWhiteSpace(dto.AccessToken))
                {
                    return new CloudVerifyResult(false, false, null, null, "پاسخ سرور نامعتبر بود.");
                }

                var label = string.IsNullOrWhiteSpace(dto.MaskedContact) ? dto.DisplayName : dto.MaskedContact;
                _state.AccessToken = dto.AccessToken;
                _state.AccountLabel = label;
                _state.UserId = dto.UserId;
                _state.DisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? null : dto.DisplayName.Trim();
                _state.AutoSyncEnabled = true;
                _state.LastSyncHash = null;
                _lastWebSsoAttemptUserId = 0;
                _lastWebAdoptAttemptUserId = 0;
                SaveProtectedState(_state);
                StateChanged?.Invoke(this, EventArgs.Empty);

                var meta = await CheckMetaAsync().ConfigureAwait(false);
                return new CloudVerifyResult(true, meta.Exists, meta.UpdatedAtUtc, label, null);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] VerifyOtp error: {ex.Message}");
                return new CloudVerifyResult(false, false, null, null, "خطا در ارتباط با سرور کپل‌آرت.");
            }
        }

        public Task SetAutoSyncEnabledAsync(bool enabled)
        {
            _state.AutoSyncEnabled = enabled && IsSignedIn;
            SaveProtectedState(_state);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public async Task<CloudSyncActionResult> SyncNowAsync(bool silent = false)
        {
            if (!IsSignedIn)
                return new CloudSyncActionResult(false, false, true, "وارد حساب کاربری نشده‌اید.");

            if (!await _syncLock.WaitAsync(0).ConfigureAwait(false))
                return new CloudSyncActionResult(true, true, false, null);

            try
            {
                string appVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0";
                string payloadJson = await _backupService.BuildBackupJsonAsync(appVersion, forCloudSync: true).ConfigureAwait(false);
                string hash = ComputeSha256Hex(payloadJson);

                if (silent &&
                    !string.IsNullOrEmpty(_state.LastSyncHash) &&
                    string.Equals(_state.LastSyncHash, hash, StringComparison.OrdinalIgnoreCase))
                {
                    return new CloudSyncActionResult(true, true, false, null);
                }

                var reqJson = JsonSerializer.Serialize(new AppSyncUploadRequest
                {
                    SchemaVersion = 1,
                    AppVersion = appVersion,
                    PayloadJson = payloadJson
                }, JsonOptions);

                using var req = new HttpRequestMessage(HttpMethod.Put, AppConstants.Urls.AppSyncWindowsBase)
                {
                    Content = new StringContent(reqJson, Encoding.UTF8, "application/json")
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _state.AccessToken);

                using var response = await CreateClient().SendAsync(req).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    ClearLocalSession();
                    return new CloudSyncActionResult(false, false, true, "نشست شما منقضی شده است. لطفاً دوباره وارد شوید.");
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    ClearLocalSession();
                    return new CloudSyncActionResult(false, false, true, "این نشست متعلق به این برنامه نیست. لطفاً دوباره وارد شوید.");
                }

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return new CloudSyncActionResult(false, false, false, TryReadError(body) ?? "تعداد درخواست‌ها زیاد است. لطفاً کمی بعد دوباره تلاش کنید.");
                }

                if (!response.IsSuccessStatusCode)
                {
                    return new CloudSyncActionResult(false, false, false, TryReadError(body) ?? "ذخیره بکاپ ابری ناموفق بود.");
                }

                var dto = JsonSerializer.Deserialize<AppSyncUploadResponse>(body, JsonOptions);
                _state.LastSyncHash = dto?.PayloadHash ?? hash;
                _state.LastSyncUtc = dto?.UpdatedAtUtc ?? DateTime.UtcNow;
                SaveProtectedState(_state);
                StateChanged?.Invoke(this, EventArgs.Empty);

                return new CloudSyncActionResult(true, dto?.Unchanged ?? false, false, null);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] SyncNow error: {ex.Message}");
                return new CloudSyncActionResult(false, false, false, "خطا در ارتباط با اینترنت.");
            }
            finally
            {
                _syncLock.Release();
            }
        }

        public async Task<CloudSyncActionResult> RestoreFromCloudAsync(DataImportMode mode)
        {
            if (!IsSignedIn)
                return new CloudSyncActionResult(false, false, true, "ابتدا وارد حساب کاربری شوید.");

            await _syncLock.WaitAsync().ConfigureAwait(false);
            _isApplyingRemote = true;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, AppConstants.Urls.AppSyncWindowsBase);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _state.AccessToken);

                using var response = await CreateClient().SendAsync(req).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    ClearLocalSession();
                    return new CloudSyncActionResult(false, false, true, "نشست شما منقضی شده است.");
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    ClearLocalSession();
                    return new CloudSyncActionResult(false, false, true, "این نشست متعلق به این برنامه نیست. لطفاً دوباره وارد شوید.");
                }

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    return new CloudSyncActionResult(false, false, false, TryReadError(body) ?? "تعداد درخواست‌ها زیاد است. لطفاً کمی بعد دوباره تلاش کنید.");

                if (response.StatusCode == HttpStatusCode.NotFound)
                    return new CloudSyncActionResult(false, false, false, "بکاپ ابری برای حساب شما پیدا نشد.");

                if (!response.IsSuccessStatusCode)
                    return new CloudSyncActionResult(false, false, false, TryReadError(body) ?? "دریافت بکاپ ابری ناموفق بود.");

                var dto = JsonSerializer.Deserialize<AppSyncDownloadResponse>(body, JsonOptions);
                if (dto == null || string.IsNullOrWhiteSpace(dto.PayloadJson))
                    return new CloudSyncActionResult(false, false, false, "محتوای بکاپ ابری نامعتبر است.");

                var summary = await _backupService.ImportFromJsonAsync(dto.PayloadJson, mode).ConfigureAwait(false);
                if (!summary.Success)
                    return new CloudSyncActionResult(false, false, false, summary.ErrorMessage ?? "بازگردانی اطلاعات بکاپ ناموفق بود.");

                _state.LastSyncHash = dto.PayloadHash;
                _state.LastSyncUtc = dto.UpdatedAtUtc;
                SaveProtectedState(_state);
                StateChanged?.Invoke(this, EventArgs.Empty);

                return new CloudSyncActionResult(true, false, false, null);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] Restore error: {ex.Message}");
                return new CloudSyncActionResult(false, false, false, "خطا در بازیابی اطلاعات از ابر.");
            }
            finally
            {
                _isApplyingRemote = false;
                _syncLock.Release();
            }
        }

        public bool ShouldAttemptAutoWebSso(int currentWebUserId)
        {
            if (!IsSignedIn || UserId <= 0)
                return false;

            if (currentWebUserId == UserId)
                return false;

            return _lastWebSsoAttemptUserId != UserId;
        }

        public void MarkAutoWebSsoAttempted(int userId)
        {
            _lastWebSsoAttemptUserId = userId;
        }

        public async Task<string?> RequestWebSsoUrlAsync(string? targetUrl)
        {
            if (!IsSignedIn)
                return null;

            try
            {
                string returnUrl = "/";
                if (!string.IsNullOrWhiteSpace(targetUrl) &&
                    Uri.TryCreate(targetUrl, UriKind.Absolute, out var targetUri) &&
                    string.Equals(targetUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                    IsKopolArtHost(targetUri.Host))
                {
                    var pq = targetUri.PathAndQuery;
                    if (!pq.StartsWith("/auth/app-sso", StringComparison.OrdinalIgnoreCase) &&
                        !pq.StartsWith("/logoff", StringComparison.OrdinalIgnoreCase))
                    {
                        returnUrl = pq;
                    }
                }

                var payload = JsonSerializer.Serialize(new AppWebSsoTicketRequest { ReturnUrl = returnUrl }, JsonOptions);
                using var req = new HttpRequestMessage(HttpMethod.Post, AppConstants.Urls.AppAuthWebSsoTicket)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _state.AccessToken);

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                using var response = await CreateClient().SendAsync(req, cts.Token).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    ClearLocalSession();
                    return null;
                }

                if (!response.IsSuccessStatusCode)
                    return null;

                var body = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                var dto = JsonSerializer.Deserialize<AppWebSsoTicketResponse>(body, JsonOptions);
                if (dto == null ||
                    string.IsNullOrWhiteSpace(dto.SsoUrl) ||
                    !Uri.TryCreate(dto.SsoUrl, UriKind.Absolute, out var ssoUri) ||
                    !string.Equals(ssoUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                    !IsKopolArtHost(ssoUri.Host))
                {
                    return null;
                }

                return dto.SsoUrl;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] RequestWebSsoUrl error: {ex.Message}");
                return null;
            }
        }

        public async Task<bool> TryAdoptWebSessionAsync(int observedWebUserId, string? cookieHeader)
        {
            if (observedWebUserId <= 0 || string.IsNullOrWhiteSpace(cookieHeader))
                return false;

            if (!cookieHeader.Contains($"{AppConstants.Cookies.AuthCookie}=", StringComparison.OrdinalIgnoreCase))
                return false;

            if (IsSignedIn && UserId == observedWebUserId)
                return false;

            if (_isAdoptingWebSession || _lastWebAdoptAttemptUserId == observedWebUserId)
                return false;

            _isAdoptingWebSession = true;
            _lastWebAdoptAttemptUserId = observedWebUserId;
            try
            {
                string deviceName = string.IsNullOrWhiteSpace(Environment.MachineName) ? "Windows PC" : Environment.MachineName;
                var payload = JsonSerializer.Serialize(new AppAuthAdoptWebSessionRequest
                {
                    AppKey = AppKey,
                    DeviceName = deviceName
                }, JsonOptions);

                using var req = new HttpRequestMessage(HttpMethod.Post, AppConstants.Urls.AppAuthFromWebSession)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
                req.Headers.Add("X-KopolArt-App", AppKey);
                req.Headers.TryAddWithoutValidation("Cookie", cookieHeader);

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                using var response = await CreateClient().SendAsync(req, cts.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                    return false;

                var body = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                var dto = JsonSerializer.Deserialize<AppAuthVerifyResponse>(body, JsonOptions);
                if (dto == null || string.IsNullOrWhiteSpace(dto.AccessToken))
                    return false;

                var label = string.IsNullOrWhiteSpace(dto.MaskedContact) ? dto.DisplayName : dto.MaskedContact;
                _state.AccessToken = dto.AccessToken;
                _state.AccountLabel = label;
                _state.UserId = dto.UserId;
                _state.DisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? null : dto.DisplayName.Trim();
                _state.AutoSyncEnabled = true;
                _state.LastSyncHash = null;
                _lastWebSsoAttemptUserId = dto.UserId;
                SaveProtectedState(_state);
                StateChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] TryAdoptWebSession error: {ex.Message}");
                _lastWebAdoptAttemptUserId = 0;
                return false;
            }
            finally
            {
                _isAdoptingWebSession = false;
            }
        }

        private static bool IsKopolArtHost(string host)
        {
            var trimmed = (host ?? string.Empty).TrimEnd('.');
            return trimmed.Equals(AppConstants.Urls.Domain, StringComparison.OrdinalIgnoreCase) ||
                   trimmed.EndsWith("." + AppConstants.Urls.Domain, StringComparison.OrdinalIgnoreCase);
        }

        public async Task SignOutAsync()
        {
            try
            {
                if (!string.IsNullOrEmpty(_state.AccessToken))
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, AppConstants.Urls.AppAuthLogout);
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _state.AccessToken);
                    using var _ = await CreateClient().SendAsync(req).ConfigureAwait(false);
                }
            }
            catch
            {
                // Always clear local session even if offline
            }
            finally
            {
                ClearLocalSession();
            }
        }

        public void ScheduleAutoSync()
        {
            if (_isApplyingRemote || !AutoSyncEnabled)
                return;

            CancellationTokenSource newCts;
            CancellationToken token;
            lock (_debounceLock)
            {
                if (_disposed)
                    return;

                var prev = _debounceCts;
                newCts = new CancellationTokenSource();
                _debounceCts = newCts;
                token = newCts.Token;
                try { prev?.Cancel(); } catch (ObjectDisposedException) { }
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(AutoSyncDebounce, token).ConfigureAwait(false);
                    if (!token.IsCancellationRequested && AutoSyncEnabled)
                    {
                        await SyncNowAsync(silent: true).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    // newer change arrived
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[CloudSync] AutoSync error: {ex.Message}");
                }
                finally
                {
                    lock (_debounceLock)
                    {
                        if (ReferenceEquals(_debounceCts, newCts))
                            _debounceCts = null;
                    }
                    newCts.Dispose();
                }
            });
        }

        public void Dispose()
        {
            CancellationTokenSource? pending;
            lock (_debounceLock)
            {
                if (_disposed)
                    return;

                _disposed = true;
                pending = _debounceCts;
                _debounceCts = null;
            }

            try { pending?.Cancel(); } catch (ObjectDisposedException) { }
            _syncLock.Dispose();
        }

        private async Task<AppSyncMetaResponse> CheckMetaAsync()
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, $"{AppConstants.Urls.AppSyncWindowsBase}/meta");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _state.AccessToken);
                using var response = await CreateClient().SendAsync(req).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                    return new AppSyncMetaResponse { Exists = false };

                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonSerializer.Deserialize<AppSyncMetaResponse>(body, JsonOptions) ?? new AppSyncMetaResponse { Exists = false };
            }
            catch
            {
                return new AppSyncMetaResponse { Exists = false };
            }
        }

        public bool ShouldShowLoginNudge(int sessionCount)
        {
            if (IsSignedIn)
                return false;

            if (sessionCount < NudgeMinSessions)
                return false;

            if (_state.LoginNudgeDismissed)
                return false;

            if (_state.LoginNudgeLastUtc.HasValue &&
                (DateTime.UtcNow - _state.LoginNudgeLastUtc.Value).TotalDays < NudgeIntervalDays)
            {
                return false;
            }

            return true;
        }

        public void MarkLoginNudgeShown()
        {
            _state.LoginNudgeLastUtc = DateTime.UtcNow;
            SaveProtectedState(_state);
        }

        public void DismissLoginNudgePermanently()
        {
            _state.LoginNudgeDismissed = true;
            _state.LoginNudgeLastUtc = DateTime.UtcNow;
            SaveProtectedState(_state);
        }

        private void ClearLocalSession()
        {
            lock (_debounceLock)
            {
                try { _debounceCts?.Cancel(); } catch (ObjectDisposedException) { }
            }
            bool nudgeDismissed = _state.LoginNudgeDismissed;
            DateTime? nudgeLastUtc = _state.LoginNudgeLastUtc;
            _state = new CloudAuthLocalState
            {
                LoginNudgeDismissed = nudgeDismissed,
                LoginNudgeLastUtc = nudgeLastUtc
            };
            _lastWebSsoAttemptUserId = 0;
            _lastWebAdoptAttemptUserId = 0;
            if (nudgeDismissed || nudgeLastUtc.HasValue)
            {
                SaveProtectedState(_state);
            }
            else
            {
                try
                {
                    if (File.Exists(_authFilePath))
                        File.Delete(_authFilePath);
                }
                catch { }
            }
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private CloudAuthLocalState LoadProtectedState()
        {
            try
            {
                if (!File.Exists(_authFilePath))
                    return new CloudAuthLocalState();

                var encrypted = File.ReadAllBytes(_authFilePath);
                var plainBytes = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                var json = Encoding.UTF8.GetString(plainBytes);
                return JsonSerializer.Deserialize<CloudAuthLocalState>(json, JsonOptions) ?? new CloudAuthLocalState();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] LoadProtectedState error: {ex.Message}");
                return new CloudAuthLocalState();
            }
        }

        private void SaveProtectedState(CloudAuthLocalState state)
        {
            try
            {
                var json = JsonSerializer.Serialize(state, JsonOptions);
                var plainBytes = Encoding.UTF8.GetBytes(json);
                var encrypted = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
                var tempPath = _authFilePath + ".tmp";
                File.WriteAllBytes(tempPath, encrypted);
                File.Move(tempPath, _authFilePath, overwrite: true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] SaveProtectedState error: {ex.Message}");
            }
        }

        private static AppAuthOtpResponse? TryDeserializeOtpResponse(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;
            try
            {
                return JsonSerializer.Deserialize<AppAuthOtpResponse>(body, JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        private static string? TryReadError(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;
            try
            {
                return JsonSerializer.Deserialize<AppSyncErrorResponse>(body, JsonOptions)?.Message;
            }
            catch
            {
                return null;
            }
        }

        private static string ComputeSha256Hex(string input)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
