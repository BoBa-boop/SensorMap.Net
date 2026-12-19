using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Connection
{
    public record class ConnectionSettings
    {
        public string Host {  get; set; }
        public DateTime PollInterval { get; set; }
        public bool Timeout {  get; set; }
    }
}
