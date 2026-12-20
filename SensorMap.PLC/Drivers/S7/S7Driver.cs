using S7.Net;
using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Pooling;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Drivers.S7
{
    /// <summary>
    /// Драйвер Siemens S7 (S7-300/400/1200/1500) на библиотеке S7.Net. Только чтение.
    /// Адреса группируются через <see cref="ReadPlanner"/> в диапазоны байтов, каждый диапазон читается одним запросом,
    /// значения достаёт <see cref="ValueDecoder"/>. Области, которые драйвер пока не умеет читать (PEW/PAW),
    /// возвращаются с качеством Bad. Любая ошибка связи пробрасывается исключением,
    /// а паузы и переподключение обрабатывает <see cref="Polling.ControllerSession"/>.
    /// </summary>
    public sealed class S7Driver : IControllerDriver
    {
        private readonly ReadPlanner _planner;
        private Plc? _plc;
        private volatile ConnectionState _state = ConnectionState.Disconnected;

        public S7Driver(ReadPlanner? planner = null) => _planner = planner ?? new ReadPlanner();

        public ConnectionState State => _state;

        public async Task ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
        {
            if (!S7ConnectionOptions.TryCreate(settings, out var options, out var error))
                throw new InvalidOperationException(error);

            _state = ConnectionState.Connecting;
            var plc = new Plc(options!.Cpu, options.Host, options.Rack, options.Slot)
            {
                ReadTimeout = (int)settings.Timeout.TotalMilliseconds
            };
            try
            {
                await plc.OpenAsync(cancellationToken).ConfigureAwait(false);
                _plc = plc;
                _state = ConnectionState.Connected;
            }
            catch
            {
                plc.Close();
                _state = ConnectionState.Faulted;
                throw;
            }
        }

        public async Task<IReadOnlyList<SignalValue>> ReadAsync(
            IReadOnlyList<SignalAddress> addresses, CancellationToken cancellationToken)
        {
            var plc = _plc ?? throw new InvalidOperationException("Нет подключения к контроллеру.");

            var plan = _planner.Plan(addresses);
            var buffers = new byte[]?[plan.Ranges.Count];
            try
            {
                for (var i = 0; i < plan.Ranges.Count; i++)
                {
                    var range = plan.Ranges[i];
                    if (!TryMapArea(range.Area, out var dataType)) continue; // буфер null -> Bad
                    buffers[i] = await plc.ReadBytesAsync(
                        dataType, range.DbNumber, range.StartByte, range.Length, cancellationToken)
                        .ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                _state = ConnectionState.Faulted;
                throw;
            }

            var result = new SignalValue[addresses.Count];
            for (var i = 0; i < addresses.Count; i++)
            {
                var rangeIndex = plan.RangeIndexByAddress[i];
                var buffer = buffers[rangeIndex];
                result[i] = buffer is null
                    ? SignalValue.Empty(addresses[i], SignalQuality.Bad)
                    : ValueDecoder.Decode(addresses[i], buffer, plan.Ranges[rangeIndex].StartByte);
            }
            return result;
        }

        /// <summary>Сопоставляет нашу область памяти с областью S7.Net. Периферия (PEW/PAW) пока не поддерживается.</summary>
        private static bool TryMapArea(MemoryArea area, out DataType dataType)
        {
            switch (area)
            {
                case MemoryArea.Input: dataType = DataType.Input; return true;
                case MemoryArea.Output: dataType = DataType.Output; return true;
                case MemoryArea.Memory: dataType = DataType.Memory; return true;
                case MemoryArea.DataBlock: dataType = DataType.DataBlock; return true;
                default: dataType = default; return false;
            }
        }

        public ValueTask DisposeAsync()
        {
            _plc?.Close();
            _plc = null;
            _state = ConnectionState.Disconnected;
            return ValueTask.CompletedTask;
        }
    }
}
