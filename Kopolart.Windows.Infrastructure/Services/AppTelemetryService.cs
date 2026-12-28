using Kopolart.Windows.Application.Interfaces;
using Kopolart.Windows.Domain.Constants;
using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Kopolart.Windows.Infrastructure.Services
{
    /// <summary>
    /// Sends a lightweight, anonymous daily foreground heartbeat (max once per 24h or on app upgrade).
    /// Stores only a random Guid and last ping timestamp in %LocalAppData%\Kopolart\telemetry.json.
    /// </summary>
    public sealed class AppTelemetryService : IAppTelemetryService
    {
        private const string AppKey = "kopolart-windows";
        private const string Channel = "Windows";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

        private static readonly string StatePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppConstants.Paths.AppDataFolderName,
            "telemetry.json");

        private sealed class TelemetryState
        {
            public Guid InstallId { get; set; }
            public long LastPingUtcTicks { get; set; }
            public string LastPingVersion { get; set; } = string.Empty;
        }

        private sealed class PingPayload
        {
            public string appKey { get; set; } = string.Empty;
            public Guid installId { get; set; }
            public string appVersion { get; set; } = string.Empty;
            public string channel { get; set; } = string.Empty;
            public string osVersion { get; set; } = string.Empty;
        }

        public Task SendDailyPingAsync() => Task.Run(async () =>
        {
            try
            {
                await Task.Delay(3000).ConfigureAwait(false);

                var state = LoadState();
                if (state.InstallId == Guid.Empty)
                {
                    state.InstallId = Guid.NewGuid();
                    SaveState(state);
                }

                var version = ResolveAppVersion();
                var now = DateTime.UtcNow;

                if (string.Equals(state.LastPingVersion, version, StringComparison.Ordinal) &&
                    state.LastPingUtcTicks > 0 &&
                    (now - new DateTime(state.LastPingUtcTicks, DateTimeKind.Utc)).TotalHours < 24)
                {
                    return;
                }

                var payload = new PingPayload
                {
                    appKey = AppKey,
                    installId = state.InstallId,
                    appVersion = version,
                    channel = Channel,
                    osVersion = ResolveOsVersion()
                };

                var json = JsonSerializer.Serialize(payload);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var resp = await Http.PostAsync(AppConstants.Urls.AppTelemetryPing, content).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode)
                {
                    state.LastPingUtcTicks = now.Ticks;
                    state.LastPingVersion = version;
                    SaveState(state);
                }
            }
            catch
            {
                // Silent best-effort telemetry
            }
        });

        private static string ResolveAppVersion()
        {
            var info = Assembly.GetEntryAssembly()
                ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                var plus = info.IndexOf('+');
                return plus > 0 ? info[..plus] : info;
            }
            var v = Assembly.GetEntryAssembly()?.GetName().Version;
            return v != null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "1.0.0";
        }

        private static string ResolveOsVersion()
        {
            var v = Environment.OSVersion.Version;
            if (v.Major == 10 && v.Build >= 22000) return "Windows 11";
            if (v.Major == 10) return "Windows 10";
            return $"Windows {v.Major}.{v.Minor}";
        }

        private static TelemetryState LoadState()
        {
            try
            {
                if (!File.Exists(StatePath)) return new TelemetryState();
                var text = File.ReadAllText(StatePath, Encoding.UTF8);
                return JsonSerializer.Deserialize<TelemetryState>(text) ?? new TelemetryState();
            }
            catch
            {
                return new TelemetryState();
            }
        }

        private static void SaveState(TelemetryState state)
        {
            try
            {
                var dir = Path.GetDirectoryName(StatePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var tmp = StatePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(state), Encoding.UTF8);
                if (File.Exists(StatePath)) File.Delete(StatePath);
                File.Move(tmp, StatePath);
            }
            catch
            {
                // ignored
            }
        }
    }
}
