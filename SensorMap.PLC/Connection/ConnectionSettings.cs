using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Connection
{
    /// <summary>
    /// Параметры подключения к контроллеру. Общие поля типизированы, а всё, что зависит от протокола
    /// (тип CPU, rack, slot и т.п.), лежит в <see cref="Parameters"/> и вводится пользователем.
    /// </summary>
    public sealed record ConnectionSettings
    {
        /// <summary>Протокол: "S7", позже "ModbusTcp", "OpcUa".</summary>
        public string Protocol { get; init; } = "S7";

        /// <summary>IP-адрес или имя хоста контроллера.</summary>
        public string Host { get; init; } = string.Empty;

        /// <summary>Период опроса.</summary>
        public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(500);

        /// <summary>Максимальное время ожидания подключения или одного чтения.</summary>
        public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(3);

        /// <summary>Параметры, зависящие от протокола: "CpuType", "Rack", "Slot" и т.д.</summary>
        public IReadOnlyDictionary<string, string> Parameters { get; init; } =
            new Dictionary<string, string>();

        /// <summary>Возвращает параметр по имени без учёта регистра или null, если его нет.</summary>
        public string? GetParameter(string name) =>
            Parameters.FirstOrDefault(p =>
                string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase)).Value?.Trim();
    }
}
