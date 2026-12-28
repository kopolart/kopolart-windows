using Kopolart.Windows.Domain.Models;
using System;
using System.Threading.Tasks;

namespace Kopolart.Windows.Application.Interfaces
{
    public interface ICloudSyncService
    {
        bool IsSignedIn { get; }
        bool AutoSyncEnabled { get; }
        string? AccountLabel { get; }
        int UserId { get; }
        string? DisplayName { get; }
        DateTime? LastSyncUtc { get; }

        event EventHandler? StateChanged;

        Task<CloudOtpRequestResult> RequestOtpAsync(string contact);
        Task<CloudOtpRequestResult> RegisterAsync(string name, string email, string? phoneNumber, bool acceptTerms);
        Task<CloudVerifyResult> VerifyOtpAsync(string contact, string code);
        Task SetAutoSyncEnabledAsync(bool enabled);
        Task<CloudSyncActionResult> SyncNowAsync(bool silent = false);
        Task<CloudSyncActionResult> RestoreFromCloudAsync(DataImportMode mode);
        Task<string?> RequestWebSsoUrlAsync(string? targetUrl);
        Task<bool> TryAdoptWebSessionAsync(int observedWebUserId, string? cookieHeader);
        bool ShouldAttemptAutoWebSso(int currentWebUserId);
        void MarkAutoWebSsoAttempted(int userId);
        Task SignOutAsync();
        void ScheduleAutoSync();
        bool ShouldShowLoginNudge(int sessionCount);
        void MarkLoginNudgeShown();
        void DismissLoginNudgePermanently();
    }
}
