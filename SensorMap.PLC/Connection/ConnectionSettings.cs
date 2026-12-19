using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Connection
{
    public record class ConnectionSettings
    {
        public string Protocol { get; init; } = "S7";
        public string Host { get; init; } = string.Empty;
        public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(500);
        public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(3);
        public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();
        public string? GetParameter(string name) => 
            Parameters.FirstOrDefault(p =>
                string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase)).Value?.Trim();

    }
}
