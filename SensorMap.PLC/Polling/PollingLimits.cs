using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Polling
{
    public static class PollingLimits
    {
        public static TimeSpan MinLimit { get; } = TimeSpan.FromMilliseconds(350);
        public static TimeSpan MaxLimit { get; } = TimeSpan.FromMilliseconds(1500);
        public static TimeSpan StandLimit { get; } = TimeSpan.FromMilliseconds(50);

        public static bool IsEntryValue(TimeSpan time)
        {
            return MinLimit <= time && time <= MaxLimit;
        }
    }
}
