using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Addressing
{
    /// <summary>
    /// Разобранный адрес сигнала в памяти контроллера: где лежит значение и какого оно типа.
    /// Создаётся парсером <see cref="SignalAddressParser"/> из строки, которую ввёл пользователь.
    /// Сама строка хранится в БД как есть, а эта структура используется только при чтении.
    /// </summary>
    /// <param name="Area">Область памяти.</param>
    /// <param name="DbNumber">Номер блока данных (для остальных областей 0).</param>
    /// <param name="ByteOffset">Смещение в байтах от начала области или блока данных.</param>
    /// <param name="BitIndex">Номер бита 0..7 (только для типа Bit, иначе null).</param>
    /// <param name="DataType">Тип данных.</param>
    public readonly record struct SignalAddress(
    MemoryArea Area, int DbNumber, int ByteOffset, int? BitIndex, SignalDataType DataType)
    {
        /// <summary>Сколько байтов занимает значение в памяти контроллера.</summary>
        public int Length => DataType switch
        {
            SignalDataType.Word => 2,
            SignalDataType.DWord => 4,
            _ => 1
        };

        /// <summary>Каноничная запись адреса (латиницей), например DB5.DBX2.1, I12.3, PEW256.</summary>
        public override string ToString()
        {
            var size = DataType switch
            {
                SignalDataType.Byte => "B",
                SignalDataType.Word => "W",
                SignalDataType.DWord => "D",
                _ => "X"
            };
            var bit = DataType == SignalDataType.Bit ? $".{BitIndex}" : string.Empty;

            return Area switch
            {
                MemoryArea.DataBlock => $"DB{DbNumber}.DB{size}{ByteOffset}{bit}",
                MemoryArea.PeripheryInput => $"PE{size}{ByteOffset}",
                MemoryArea.PeripheryOutput => $"PA{size}{ByteOffset}",
                _ => DataType == SignalDataType.Bit
                    ? $"{AreaPrefix()}{ByteOffset}{bit}"
                    : $"{AreaPrefix()}{size}{ByteOffset}"
            };
        }

        private string AreaPrefix() => Area switch
        {
            MemoryArea.Input => "I",
            MemoryArea.Output => "Q",
            _ => "M"
        };
    }
}
