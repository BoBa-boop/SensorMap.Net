using SensorMap.PLC.Addressing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Pooling
{
    /// <summary>Один запрос к контроллеру: непрерывный диапазон байтов в одной области памяти.</summary>
    public sealed record ReadRange(MemoryArea Area, int DbNumber, int StartByte, int Length);

    /// <summary>
    /// План чтения: набор диапазонов и, для каждого исходного адреса, номер диапазона, в котором он лежит.
    /// </summary>
    /// <param name="Ranges">Диапазоны, которые нужно прочитать.</param>
    /// <param name="RangeIndexByAddress">RangeIndexByAddress[i] - индекс диапазона для i-го адреса из входного списка.</param>
    public sealed record ReadPlan(IReadOnlyList<ReadRange> Ranges, IReadOnlyList<int> RangeIndexByAddress);

    /// <summary>
    /// Строит минимальный набор запросов для списка адресов. Адреса одной области памяти (и одного блока данных)
    /// объединяются в непрерывные диапазоны байтов, чтобы читать контроллер несколькими запросами вместо десятков.
    /// Два соседних адреса попадают в один диапазон, если между ними не больше <see cref="MaxGapBytes"/> лишних байтов,
    /// а длина диапазона не превышает <see cref="MaxRangeLength"/> (ограничение размера пакета PDU).
    /// Для периферии (PEW/PAW) соседние адреса объединяются только вплотную: читать пропуски между модулями нельзя,
    /// такого адреса в контроллере может не быть.
    /// Это чистая логика без сети, проверяется юнит-тестами.
    /// </summary>
    public sealed class ReadPlanner
    {
        //Порог(maxGapBytes) — это максимальное число лишних байтов между двумя адресами, при котором они читаются одним запросом.

        //Маленький порог(0–4). Читается меньше лишних байтов, но больше запросов.
        //В худшем случае на каждый датчик уйдёт отдельный запрос: 80 запросов за цикл.
        //Каждый запрос — обращение по сети и нагрузка на коммуникационную часть ПЛК, а у S7-300 она небольшая.
        //Цикл может перестать укладываться в период опроса.
        //Большой порог (64 и больше). Запросов меньше, но читается много неиспользуемых байтов.
        //Для байтов это почти бесплатно: лишние 30 байт стоят микросекунды, а запрос — миллисекунды.
        //Побочный плюс: все сигналы одного запроса относятся к одному моменту времени, поэтому снимок получается согласованным.
        //Минус один: размер ответа ограничен PDU, поэтому диапазон всё равно режется на maxRangeLength (сейчас 150 байт).
        //При слишком большом пороге(maxGapBytes) выигрыш пропадает.
        //Пример.Датчики в байтах 0–9 и 40–49, разрыв 30 байт.
        //При пороге 16 это 2 запроса по 10 байт, при пороге 64 это 1 запрос на 50 байт.
        //Второй вариант чаще дешевле.
        //Периферия (PEW/PAW) сливается только вплотную, независимо от порога.
        //По пропущенным адресам модуля может не быть, и обращение к нему способно вызвать ошибку доступа к периферии.

        /// <summary>Максимальный пропуск (в байтах) между адресами, при котором диапазоны сливаются.</summary>
        public int MaxGapBytes { get; }

        /// <summary>Максимальная длина одного диапазона в байтах.</summary>
        public int MaxRangeLength { get; }

        public ReadPlanner(int maxGapBytes = 16, int maxRangeLength = 150)
        {
            if (maxGapBytes < 0) throw new ArgumentOutOfRangeException(nameof(maxGapBytes));
            if (maxRangeLength < 4) throw new ArgumentOutOfRangeException(nameof(maxRangeLength));
            MaxGapBytes = maxGapBytes;
            MaxRangeLength = maxRangeLength;
        }

        public ReadPlan Plan(IReadOnlyList<SignalAddress> addresses)
        {
            var rangeIndexByAddress = new int[addresses.Count];
            var ranges = new List<ReadRange>();

            // Группируем индексы адресов по (область, номер DB), порядок групп - по первому появлению.
            var groups = Enumerable.Range(0, addresses.Count)
                .GroupBy(i => (addresses[i].Area, addresses[i].DbNumber));

            foreach (var group in groups)
            {
                var (area, db) = group.Key;
                var gap = area is MemoryArea.PeripheryInput or MemoryArea.PeripheryOutput ? 0 : MaxGapBytes;

                var sorted = group.OrderBy(i => addresses[i].ByteOffset).ToList();
                var members = new List<int>();
                int start = 0, end = 0;

                void Flush()
                {
                    if (members.Count == 0) return;
                    var rangeIndex = ranges.Count;
                    ranges.Add(new ReadRange(area, db, start, end - start));
                    foreach (var member in members) rangeIndexByAddress[member] = rangeIndex;
                    members.Clear();
                }

                foreach (var i in sorted)
                {
                    var a = addresses[i];
                    var aStart = a.ByteOffset;
                    var aEnd = aStart + a.Length;

                    if (members.Count > 0
                        && aStart - end <= gap
                        && Math.Max(end, aEnd) - start <= MaxRangeLength)
                    {
                        end = Math.Max(end, aEnd);
                    }
                    else
                    {
                        Flush();
                        start = aStart;
                        end = aEnd;
                    }
                    members.Add(i);
                }
                Flush();
            }

            return new ReadPlan(ranges, rangeIndexByAddress);
        }
    }
}
