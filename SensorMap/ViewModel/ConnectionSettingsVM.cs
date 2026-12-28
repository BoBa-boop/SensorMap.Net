using CommunityToolkit.Mvvm.ComponentModel;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.Model;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Drivers.S7;
using SensorMap.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.ViewModel
{
    public class ConnectionSettingsVM : ReactiveObject
    {
        private string? _protocol, _host, _cpuType, _rack, _slot;
        private readonly string? _origProtocol, _origHost, _origCpu, _origRack, _origSlot;
        public string[] Protocols { get; } = { "S7", "Simulation" };

        public string? Protocol { get => _protocol; set { this.RaiseAndSetIfChanged(ref _protocol, value); Revalidate(); } }
        public string? Host { get => _host; set { this.RaiseAndSetIfChanged(ref _host, value); Revalidate(); } }
        public string? CpuType { get => _cpuType; set { this.RaiseAndSetIfChanged(ref _cpuType, value); Revalidate(); } }
        public string? Rack { get => _rack; set { this.RaiseAndSetIfChanged(ref _rack, value); Revalidate(); } }
        public string? Slot { get => _slot; set { this.RaiseAndSetIfChanged(ref _slot, value); Revalidate(); } }
       
        /// <summary>true, если пользователь изменил хотя бы один параметр подключения.</summary>
        public bool IsChanged =>
            !string.Equals(Normalize(Protocol) ?? "S7", _origProtocol, StringComparison.OrdinalIgnoreCase)
            || Normalize(Host) != _origHost
            || Normalize(CpuType) != _origCpu
            || Normalize(Rack) != _origRack
            || Normalize(Slot) != _origSlot;

        public string? Error { get; private set; }
        public bool IsValid => Error == null;

        public ConnectionSettingsVM(Mechanism m)
        {
            _protocol = string.IsNullOrWhiteSpace(m.Protocol) ? "S7" : m.Protocol;
            _host = m.Host; _cpuType = m.CpuType; _rack = m.Rack; _slot = m.Slot;

            // Снимок исходных значений в нормализованном виде
            _origProtocol = Normalize(m.Protocol) ?? "S7";   // пустой протокол в БД = S7 по умолчанию
            _origHost = Normalize(m.Host);
            _origCpu = Normalize(m.CpuType);
            _origRack = Normalize(m.Rack);
            _origSlot = Normalize(m.Slot);

            Revalidate();
        }

        private void Revalidate()
        {
            Error = Validate();
            this.RaisePropertyChanged(nameof(Error));
            this.RaisePropertyChanged(nameof(IsValid));
        }

        private string? Validate()
        {
            if (!IPValidator.IsValidIPv4(Host)) return "Укажите адрес контроллера";
            if (string.Equals(Protocol, "S7", StringComparison.OrdinalIgnoreCase))
            {
                var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (!string.IsNullOrWhiteSpace(CpuType)) parameters["CpuType"] = CpuType.Trim();
                if (!string.IsNullOrWhiteSpace(Rack)) parameters["Rack"] = Rack.Trim();
                if (!string.IsNullOrWhiteSpace(Slot)) parameters["Slot"] = Slot.Trim();

                var settings = new ConnectionSettings { Protocol = "S7", Host = Host!.Trim(), Parameters = parameters };
                if (!S7ConnectionOptions.TryCreate(settings, out _, out var error)) return error;
            }
            return null;
        }

        public void ApplyTo(Mechanism m)
        {
            m.Protocol = Normalize(Protocol);
            m.Host = Normalize(Host);
            m.CpuType = Normalize(CpuType);
            m.Rack = Normalize(Rack);
            m.Slot = Normalize(Slot);
        }

        private static string? Normalize(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        
    }
}
