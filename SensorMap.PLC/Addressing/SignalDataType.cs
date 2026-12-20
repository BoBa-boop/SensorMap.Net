using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Addressing
{
    /// <summary>
    /// Тип данных сигнала. Определяет, сколько байтов занимает значение и как оно декодируется.
    /// </summary>
    public enum SignalDataType
    {
        Bit,Word,Byte,DWord
    }
}
