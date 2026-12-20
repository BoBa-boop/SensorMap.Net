using S7.Net;
using SensorMap.PLC.Connection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Drivers.S7
{
    /// <summary>
    /// Параметры подключения S7.Net, собранные из введённых пользователем настроек:
    /// Host, а также параметры CpuType, Rack, Slot. Тип CPU вводится текстом ("S7-300", "1200"), из него берутся цифры.
    /// Если rack или slot не указаны, подставляются значения по умолчанию для данного типа CPU.
    /// </summary>
    public sealed record S7ConnectionOptions(CpuType Cpu, string Host, short Rack, short Slot)
    {
        public static bool TryCreate(ConnectionSettings settings, out S7ConnectionOptions? options, out string? error)
        {
            options = null;
            error = null;

            if (string.IsNullOrWhiteSpace(settings.Host))
            {
                error = "Не указан IP-адрес контроллера.";
                return false;
            }
            if (!TryParseCpu(settings.GetParameter("CpuType"), out var cpu))
            {
                error = "Неизвестный тип CPU. Допустимо: 300, 400, 1200, 1500.";
                return false;
            }

            var (defaultRack, defaultSlot) = DefaultRackSlot(cpu);
            if (!TryParseShort(settings.GetParameter("Rack"), defaultRack, out var rack))
            {
                error = "Rack должен быть целым числом от 0.";
                return false;
            }
            if (!TryParseShort(settings.GetParameter("Slot"), defaultSlot, out var slot))
            {
                error = "Slot должен быть целым числом от 0.";
                return false;
            }

            options = new S7ConnectionOptions(cpu, settings.Host.Trim(), rack, slot);
            return true;
        }

        /// <summary>Выделяет из текста цифры и сопоставляет с типом CPU: "S7-1200" -> S71200.</summary>
        public static bool TryParseCpu(string? text, out CpuType cpu)
        {
            var digits = new string((text ?? string.Empty).Where(char.IsDigit).ToArray());
            switch (digits)
            {
                case "300": cpu = CpuType.S7300; return true;
                case "400": cpu = CpuType.S7400; return true;
                case "1200": cpu = CpuType.S71200; return true;
                case "1500": cpu = CpuType.S71500; return true;
                default: cpu = default; return false;
            }
        }

        // Значения по документации S7.Net; проверить на стенде.
        private static (short Rack, short Slot) DefaultRackSlot(CpuType cpu) => cpu switch
        {
            CpuType.S7300 => (0, 2),
            CpuType.S7400 => (0, 3),
            _ => (0, 1) // S7-1200 / S7-1500
        };

        private static bool TryParseShort(string? text, short fallback, out short value)
        {
            if (string.IsNullOrWhiteSpace(text)) { value = fallback; return true; }
            return short.TryParse(text, out value) && value >= 0;
        }
    }
}
