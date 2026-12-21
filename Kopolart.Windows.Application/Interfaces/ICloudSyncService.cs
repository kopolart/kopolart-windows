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
        DateTime? LastSyncUtc { get; }

        event EventHandler? StateChanged;

        Task<CloudOtpRequestResult> RequestOtpAsync(string contact);
        Task<CloudVerifyResult> VerifyOtpAsync(string contact, string code);
        Task SetAutoSyncEnabledAsync(bool enabled);
        Task<CloudSyncActionResult> SyncNowAsync(bool silent = false);
        Task<CloudSyncActionResult> RestoreFromCloudAsync(DataImportMode mode);
        Task SignOutAsync();
        void ScheduleAutoSync();
    }
}
