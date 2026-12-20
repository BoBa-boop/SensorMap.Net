using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Addressing
{
    /// <summary>
    /// Область памяти контроллера, из которой читается сигнал.
    /// </summary>
    public enum MemoryArea
    {
        /// <summary>Образ процесса входов (I / E).</summary>
        Input,
        /// <summary>Образ процесса выходов (Q / A).</summary>
        Output,
        /// <summary>Меркеры (M).</summary>
        Memory,
        /// <summary>Блок данных (DB).</summary>
        DataBlock,
        /// <summary>Периферийные входы, прямой доступ к модулям (PEW / PEB / PED).</summary>
        PeripheryInput,
        /// <summary>Периферийные выходы, прямой доступ к модулям (PAW / PAB / PAD).</summary>
        PeripheryOutput
    }
}
