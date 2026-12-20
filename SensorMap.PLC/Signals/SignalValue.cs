using SensorMap.PLC.Addressing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Signals
{
    /// <summary>
    /// Результат чтения одного сигнала: какой адрес читали, что получили и насколько этому можно верить.
    /// </summary>
    /// <param name="Address">Адрес, по которому читали.</param>
    /// <param name="Value">Значение: bool для Bit, byte для Byte, short для Word, int для DWord; null, если значения нет.</param>
    /// <param name="Quality">Достоверность значения.</param>
    public sealed record SignalValue(
        SignalAddress Address,
        object? Value,
        SignalQuality Quality)
    {
        /// <summary>Значение без данных с указанным качеством (нет связи, ошибка).</summary>
        public static SignalValue Empty(SignalAddress address, SignalQuality quality)
            => new(address, null, quality);
    }
}
