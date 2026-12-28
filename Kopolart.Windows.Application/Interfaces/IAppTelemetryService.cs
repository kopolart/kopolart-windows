using System.Threading.Tasks;

namespace Kopolart.Windows.Application.Interfaces
{
    public interface IAppTelemetryService
    {
        Task SendDailyPingAsync();
    }
}
