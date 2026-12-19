using SensorMap.PLC.Addressing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Signals
{
    public record class SignalValue
    {
        SignalDataType Type { get; set; }
        object? Value { get; set; }
        SignalQuality Quality { get; set; }
        DateTimeOffset TimeOffset { get; set; }
    }
}
