using Visor.Core.Models;
namespace Visor.Core.Contracts;

public interface ITelemetryProvider : IDisposable
{
    TelemetrySnapshot ReadSnapshot();
}
