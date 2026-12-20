using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SensorMap.PLC.Addressing
{
    /// <summary>
    /// Превращает строку адреса, введённую пользователем, в <see cref="SignalAddress"/>.
    /// Понимает:
    ///  - короткую запись без префикса: 12.3, 12,3, 12 (бит 0); область берётся из defaultArea
    ///    (для датчиков Input, для устройств Output);
    ///  - области: I12.3 / E12.3 (входы), Q0.1 / A0.1 (выходы), M5.0 (метки),
    ///    с размером: IB12, EW12, QD4, MW10, MB3;
    ///  - блоки данных: DB5.DBX2.1, DB5.DBB2, DB5.DBW2, DB5.DBD2;
    ///  - периферию: PEW256, PAW256, PEB.., PED.. (также PIW/PQW).
    /// Регистр и пробелы не важны. Русские буквы, похожие на латинские (Е, А, М, В и т.п.),
    /// автоматически заменяются латинскими.
    /// Метод не бросает исключений на неверном вводе: возвращает false и текст ошибки для интерфейса.
    /// </summary>
    public static class SignalAddressParser
    {
        private const int MaxOffset = 65535;

        private static readonly Regex DbRegex = new(
            @"^DB(?<db>\d+)\.DB(?<t>[XBWD])(?<off>\d+)(?:\.(?<bit>\d+))?$", RegexOptions.Compiled);

        private static readonly Regex PeripheryRegex = new(
            @"^P(?<a>[EAIQ])(?<t>[BWD])(?<off>\d+)$", RegexOptions.Compiled);

        private static readonly Regex AreaRegex = new(
            @"^(?<a>[EIAQM])(?<t>[BWD])?(?<off>\d+)(?:\.(?<bit>\d+))?$", RegexOptions.Compiled);

        private static readonly Regex PlainRegex = new(
            @"^(?<off>\d+)?(?:[.,](?<bit>\d+))?$", RegexOptions.Compiled);

        // Кириллические буквы, внешне неотличимые от латинских.
        private static readonly Dictionary<char, char> CyrillicToLatin = new()
        {
            ['А'] = 'A',
            ['В'] = 'B',
            ['Е'] = 'E',
            ['К'] = 'K',
            ['М'] = 'M',
            ['Н'] = 'H',
            ['О'] = 'O',
            ['Р'] = 'P',
            ['С'] = 'C',
            ['Т'] = 'T',
            ['Х'] = 'X'
        };

        /// <summary>Пытается разобрать адрес. При неудаче address = default, error содержит причину.</summary>
        public static bool TryParse(string? text, MemoryArea defaultArea,
            out SignalAddress address, out string? error)
        {
            address = default;
            error = null;

            if (string.IsNullOrWhiteSpace(text))
            {
                error = "Адрес не указан.";
                return false;
            }

            var s = Normalize(text);

            var m = DbRegex.Match(s);
            if (m.Success)
            {
                return Build(MemoryArea.DataBlock, m.Groups["db"].Value, m.Groups["t"].Value,
                    m.Groups["off"].Value, OptionalGroup(m, "bit"), out address, out error);
            }

            m = PeripheryRegex.Match(s);
            if (m.Success)
            {
                var area = m.Groups["a"].Value is "E" or "I"
                    ? MemoryArea.PeripheryInput
                    : MemoryArea.PeripheryOutput;
                return Build(area, null, m.Groups["t"].Value, m.Groups["off"].Value,
                    null, out address, out error);
            }

            m = AreaRegex.Match(s);
            if (m.Success)
            {
                var area = m.Groups["a"].Value switch
                {
                    "E" or "I" => MemoryArea.Input,
                    "A" or "Q" => MemoryArea.Output,
                    _ => MemoryArea.Memory
                };
                var type = m.Groups["t"].Success ? m.Groups["t"].Value : "X";
                return Build(area, null, type, m.Groups["off"].Value, OptionalGroup(m, "bit"),
                    out address, out error);
            }

            m = PlainRegex.Match(s);
            if (m.Success && (m.Groups["off"].Success || m.Groups["bit"].Success))
            {
                if (defaultArea is not (MemoryArea.Input or MemoryArea.Output or MemoryArea.Memory))
                {
                    error = "Для адреса без префикса область по умолчанию должна быть входами, выходами или метками.";
                    return false;
                }

                // ".5" трактуется как "0.5", "12" как "12.0".
                var off = m.Groups["off"].Success ? m.Groups["off"].Value : "0";
                var bit = m.Groups["bit"].Success ? m.Groups["bit"].Value : "0";
                return Build(defaultArea, null, "X", off, bit, out address, out error);
            }

            error = "Неизвестный формат адреса. Примеры: 12.3, E12.3, Q0.1, M5.0, DB5.DBX2.1, PEW256.";
            return false;
        }

        /// <summary>Проверяет значения и собирает адрес из частей, найденных регулярным выражением.</summary>
        private static bool Build(MemoryArea area, string? db, string typeLetter, string offText,
            string? bitText, out SignalAddress address, out string? error)
        {
            address = default;
            error = null;

            var dataType = typeLetter switch
            {
                "B" => SignalDataType.Byte,
                "W" => SignalDataType.Word,
                "D" => SignalDataType.DWord,
                _ => SignalDataType.Bit
            };

            var dbNumber = 0;
            if (area == MemoryArea.DataBlock)
            {
                if (!int.TryParse(db, NumberStyles.None, CultureInfo.InvariantCulture, out dbNumber)
                    || dbNumber < 1 || dbNumber > 65535)
                {
                    error = "Номер блока данных должен быть от 1 до 65535.";
                    return false;
                }
            }

            if (!int.TryParse(offText, NumberStyles.None, CultureInfo.InvariantCulture, out var offset)
                || offset > MaxOffset)
            {
                error = $"Смещение должно быть числом от 0 до {MaxOffset}.";
                return false;
            }

            int? bitIndex = null;
            if (dataType == SignalDataType.Bit)
            {
                if (bitText is null)
                {
                    error = "Для бита нужно указать номер бита, например 12.3 или DB5.DBX2.1.";
                    return false;
                }
                if (!int.TryParse(bitText, NumberStyles.None, CultureInfo.InvariantCulture, out var bit)
                    || bit > 7)
                {
                    error = "Номер бита должен быть от 0 до 7.";
                    return false;
                }
                bitIndex = bit;
            }
            else if (bitText is not null)
            {
                error = "Для байта, слова и двойного слова номер бита не указывается.";
                return false;
            }

            address = new SignalAddress(area, dbNumber, offset, bitIndex, dataType);
            return true;
        }

        private static string? OptionalGroup(Match m, string name) =>
            m.Groups[name].Success ? m.Groups[name].Value : null;

        /// <summary>Убирает пробелы, приводит к верхнему регистру и заменяет кириллицу, похожую на латиницу.</summary>
        private static string Normalize(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (var ch in text.ToUpperInvariant())
            {
                if (char.IsWhiteSpace(ch)) continue;
                sb.Append(CyrillicToLatin.TryGetValue(ch, out var latin) ? latin : ch);
            }
            return sb.ToString();
        }
    }
}
