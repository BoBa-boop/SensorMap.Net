using SensorMap.PLC.Drivers.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Drivers.S7
{
    /// <summary>Создаёт драйвер по названию протокола из настроек подключения.</summary>
    public static class ControllerDriverFactory
    {
        public static IControllerDriver Create(string protocol) =>
            protocol.Trim().ToUpperInvariant() switch
            {
                "S7" => new S7Driver(),
                "SIMULATION" => new SimulationDriver(),
                _ => throw new NotSupportedException($"Протокол '{protocol}' не поддерживается.")
            };
    }
}
