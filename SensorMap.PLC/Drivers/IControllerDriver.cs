using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Drivers
{
    public interface IControllerDriver
    {
        void ConnectAsync();
        void ReadAsync(IReadOnlyList<SignalAddress> signals,CancellationToken cancellationToken);
        SignalValue SignalValue { get; set; }
        ConnectionState ConnectionState { get; set; }
        IAsyncDisposable asyncDisposable { get; }

    }
}
