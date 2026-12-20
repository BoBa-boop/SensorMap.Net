using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Drivers.Simulation
{
    /// <summary>
    /// Драйвер-заглушка без реального контроллера. Возвращает правдоподобные значения: биты переключаются
    /// с разным периодом (зависит от адреса), слова плавно меняются. Свойство <see cref="SimulateFault"/>
    /// имитирует обрыв связи: пока оно включено, подключение и чтение бросают IOException.
    /// Нужен, чтобы разрабатывать и тестировать интерфейс и опрос без железа.
    /// </summary>
    public sealed class SimulationDriver : IControllerDriver
    {
        private volatile bool _simulateFault;
        private volatile ConnectionState _state = ConnectionState.Disconnected;

        public ConnectionState State => _state;

        /// <summary>Включает или выключает имитацию обрыва связи.</summary>
        public bool SimulateFault
        {
            get => _simulateFault;
            set => _simulateFault = value;
        }

        public Task ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_simulateFault)
            {
                _state = ConnectionState.Faulted;
                throw new IOException("Имитация: контроллер недоступен.");
            }
            _state = ConnectionState.Connected;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<SignalValue>> ReadAsync(
            IReadOnlyList<SignalAddress> addresses, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_state != ConnectionState.Connected)
                throw new InvalidOperationException("Нет подключения к контроллеру.");
            if (_simulateFault)
            {
                _state = ConnectionState.Faulted;
                throw new IOException("Имитация: связь с контроллером потеряна.");
            }

            var now = DateTimeOffset.UtcNow;
            var seconds = now.ToUnixTimeMilliseconds() / 1000.0;

            var result = new SignalValue[addresses.Count];
            for (var i = 0; i < addresses.Count; i++)
            {
                var a = addresses[i];
                // Сид зависит от адреса: разные сигналы меняются несинхронно.
                var seed = a.ByteOffset * 8 + (a.BitIndex ?? 0) + (int)a.Area * 1000;
                object value = a.DataType switch
                {
                    SignalDataType.Bit => (long)(seconds / (2 + seed % 5)) % 2 == 0,
                    SignalDataType.Byte => (byte)((long)seconds % 256),
                    SignalDataType.Word => (short)(Math.Sin(seconds / 5 + seed) * 10000 + 10000),
                    _ => (int)(seconds * 10) + seed
                };
                result[i] = new SignalValue(a, value, SignalQuality.Good);
            }
            return Task.FromResult<IReadOnlyList<SignalValue>>(result);
        }

        public ValueTask DisposeAsync()
        {
            _state = ConnectionState.Disconnected;
            return ValueTask.CompletedTask;
        }
    }
}
