using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Connection
{
    /// <summary>
    /// Состояние соединения с контроллером.
    /// </summary>
    public enum ConnectionState
    {
        Disconnected,
        Connecting,
        Connected,
        /// <summary>Связь потеряна или соединение не удалось установить; ждём следующую попытку.</summary>
        Faulted
    }
}
