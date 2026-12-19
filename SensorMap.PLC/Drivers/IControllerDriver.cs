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
    public interface IControllerDriver:IAsyncDisposable
    {
        Task ConnectAsync(ConnectionSettings connectionSettings, CancellationToken cancellationToken);
        Task<IReadOnlyList<SignalValue>> ReadAsync(IReadOnlyList<SignalAddress> signals,CancellationToken cancellationToken);
        SignalValue SignalValue { get;}
        ConnectionState ConnectionState { get; }

        //Составить метод перевода типа CPU для значения s7
        //static bool TryParseCpu(string? text, out CpuType cpu)
        //{
        //    var digits = new string ((text ?? "").Where(char.IsDigit).ToArray());
        //    switch (digits)
        //    {
        //        case "300": cpu = CpuType.S7300;
        //        case "400": cpu = CpuType.S7400;
        //        case "1200": cpu = CpuType.S71200;
        //        case "1500": cpu = CpuType.S71500;
        //            default: cpu=default;
        //    }
        //}
    }
}
