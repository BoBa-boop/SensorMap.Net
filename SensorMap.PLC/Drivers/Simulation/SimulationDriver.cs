using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Drivers.Simulation
{
    public class SimulationDriver : IControllerDriver
    {
        public SignalValue SignalValue => throw new NotImplementedException();

        public ConnectionState ConnectionState => throw new NotImplementedException();

        public Task ConnectAsync(ConnectionSettings connectionSettings, CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }

        public ValueTask DisposeAsync()
        {
            throw new NotImplementedException();
        }

        public Task<IReadOnlyList<SignalValue>> ReadAsync(IReadOnlyList<SignalAddress> signals, CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }
    }
}
