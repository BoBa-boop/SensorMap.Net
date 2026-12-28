using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.Services
{
    public static class IPValidator
    {/// <summary>Проверяет IPv4-адрес вида 192.168.1.85 (ровно 4 части, каждая 0–255).</summary>
        public static bool IsValidIPv4(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;

            var parts = text.Trim().Split('.');
            if (parts.Length != 4) return false;

            // Каждая часть только из цифр, без пустых и без знаков
            foreach (var part in parts)
                if (part.Length == 0 || part.Length > 3 || !part.All(char.IsAsciiDigit)) return false;

            return IPAddress.TryParse(text.Trim(), out var ip)
                   && ip.AddressFamily == AddressFamily.InterNetwork;
        }
    }
}
