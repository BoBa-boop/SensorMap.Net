using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Drivers
{
    /// <summary>
    /// Драйвер протокола связи с контроллером (S7, Modbus, OPC UA...). Только чтение.
    /// Драйвер не рассчитан на параллельные вызовы, вызовы сериализует <see cref="Pooling.ControllerSession"/>.
    /// </summary>
    public interface IControllerDriver : IAsyncDisposable
    {
        /// <summary>Текущее состояние соединения.</summary>
        ConnectionState State { get; }

        /// <summary>Устанавливает соединение. Бросает исключение, если не удалось.</summary>
        Task ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken);

        /// <summary>
        /// Читает значения по адресам. Результат того же размера и в том же порядке, что и addresses.
        /// При потере связи бросает исключение.
        /// </summary>
        Task<IReadOnlyList<SignalValue>> ReadAsync(
            IReadOnlyList<SignalAddress> addresses, CancellationToken cancellationToken);
    }
}
