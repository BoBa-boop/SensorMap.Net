using SensorMap.PLC.Addressing;
using SensorMap.PLC.Signals;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Pooling
{
    /// <summary>
    /// Достаёт значение сигнала из байтов, прочитанных диапазоном (см. <see cref="ReadPlanner"/>).
    /// Для бита выделяет нужный разряд, для слова и двойного слова собирает число в порядке байтов Siemens
    /// (старший байт первым). Если сигнал выходит за границы прочитанных байтов, возвращает значение с качеством Bad.
    /// Используется драйверами, которые читают память целыми диапазонами (S7, Modbus).
    /// </summary>
    public static class ValueDecoder
    {
        /// <param name="address">Какой сигнал нужно достать.</param>
        /// <param name="rangeBytes">Байты, прочитанные из контроллера одним диапазоном.</param>
        /// <param name="rangeStartByte">Смещение первого байта диапазона в области памяти.</param>

        public static SignalValue Decode(SignalAddress address, ReadOnlySpan<byte> rangeBytes,
            int rangeStartByte)
        {
            var index = address.ByteOffset - rangeStartByte;
            if (index < 0 || index + address.Length > rangeBytes.Length)
                return SignalValue.Empty(address, SignalQuality.Bad);

            var data = rangeBytes.Slice(index, address.Length);

            object value;
            switch (address.DataType)
            {
                case SignalDataType.Bit:
                    if (address.BitIndex is not (>= 0 and <= 7))
                        return SignalValue.Empty(address, SignalQuality.Bad);
                    value = (data[0] & (1 << address.BitIndex.Value)) != 0;
                    break;
                case SignalDataType.Byte:
                    value = data[0];
                    break;
                case SignalDataType.Word:
                    value = BinaryPrimitives.ReadInt16BigEndian(data);
                    break;
                case SignalDataType.DWord:
                    value = BinaryPrimitives.ReadInt32BigEndian(data);
                    break;
                default:
                    return SignalValue.Empty(address, SignalQuality.Bad);
            }

            return new SignalValue(address, value, SignalQuality.Good);
        }
    }
}
