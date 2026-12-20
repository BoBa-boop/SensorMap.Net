using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Signals
{
    /// <summary>
    /// Достоверность прочитанного значения. Интерфейс по ней решает, как показывать сигнал.
    /// </summary>
    public enum SignalQuality
    {
        /// <summary>Значение получено от контроллера.</summary>
        Good,
        /// <summary>Контроллер ответил, но значение не удалось получить или декодировать.</summary>
        Bad,
        /// <summary>Значение устарело (давно не обновлялось).</summary>
        Stale,
        /// <summary>Нет связи с контроллером.</summary>
        NoConnection,
        /// <summary>Адрес введён неверно, сигнал не читается.</summary>
        InvalidAddress
    }
}
