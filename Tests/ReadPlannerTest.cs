using SensorMap.PLC.Addressing;
using SensorMap.PLC.Pooling;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Tests
{
    /// <summary>Проверки планировщика чтения: объединение адресов в диапазоны.</summary>
    public class ReadPlannerTests
    {
        private static SignalAddress Bit(MemoryArea area, int offset, int bit = 0, int db = 0) =>
            new(area, db, offset, bit, SignalDataType.Bit);

        [Fact]
        public void Bits_in_one_byte_make_a_single_one_byte_range()
        {
            var plan = new ReadPlanner().Plan(new[]
            {
            Bit(MemoryArea.Input, 5, 0), Bit(MemoryArea.Input, 5, 3), Bit(MemoryArea.Input, 5, 7)
        });
            var r = Assert.Single(plan.Ranges);
            Assert.Equal(5, r.StartByte);
            Assert.Equal(1, r.Length);
            Assert.All(plan.RangeIndexByAddress, i => Assert.Equal(0, i));
        }

        [Fact]
        public void Close_addresses_are_merged_and_far_ones_are_not()
        {
            var planner = new ReadPlanner(maxGapBytes: 16);
            var plan = planner.Plan(new[]
            {
            Bit(MemoryArea.Input, 0), Bit(MemoryArea.Input, 17), // разрыв 16 байт: сливаются
            Bit(MemoryArea.Input, 100)                            // далеко: отдельный диапазон
        });
            Assert.Equal(2, plan.Ranges.Count);
            Assert.Equal(new ReadRange(MemoryArea.Input, 0, 0, 18), plan.Ranges[0]);
            Assert.Equal(new ReadRange(MemoryArea.Input, 0, 100, 1), plan.Ranges[1]);
        }

        [Fact]
        public void Gap_just_over_the_threshold_splits_the_range()
        {
            var plan = new ReadPlanner(maxGapBytes: 16)
                .Plan(new[] { Bit(MemoryArea.Input, 0), Bit(MemoryArea.Input, 18) });
            Assert.Equal(2, plan.Ranges.Count);
        }

        [Fact]
        public void Threshold_changes_the_number_of_requests()
        {
            var addresses = new[] { Bit(MemoryArea.Input, 0), Bit(MemoryArea.Input, 10), Bit(MemoryArea.Input, 20) };
            Assert.Equal(3, new ReadPlanner(maxGapBytes: 4).Plan(addresses).Ranges.Count);
            Assert.Equal(1, new ReadPlanner(maxGapBytes: 16).Plan(addresses).Ranges.Count);
        }

        [Fact]
        public void Different_areas_and_data_blocks_are_never_mixed()
        {
            var plan = new ReadPlanner().Plan(new[]
            {
            Bit(MemoryArea.Input, 0), Bit(MemoryArea.Output, 0), Bit(MemoryArea.Memory, 0),
            Bit(MemoryArea.DataBlock, 0, db: 1), Bit(MemoryArea.DataBlock, 0, db: 2)
        });
            Assert.Equal(5, plan.Ranges.Count);
        }

        [Fact]
        public void Range_length_is_limited()
        {
            var addresses = Enumerable.Range(0, 300).Select(i => Bit(MemoryArea.Input, i)).ToArray();
            var plan = new ReadPlanner(maxGapBytes: 16, maxRangeLength: 100).Plan(addresses);
            Assert.Equal(3, plan.Ranges.Count);
            Assert.All(plan.Ranges, r => Assert.True(r.Length <= 100));
        }

        [Fact]
        public void Periphery_is_merged_only_when_adjacent()
        {
            var w = (int off) => new SignalAddress(MemoryArea.PeripheryInput, 0, off, null, SignalDataType.Word);
            var plan = new ReadPlanner(maxGapBytes: 16).Plan(new[] { w(256), w(258), w(262) });
            Assert.Equal(2, plan.Ranges.Count);
            Assert.Equal(new ReadRange(MemoryArea.PeripheryInput, 0, 256, 4), plan.Ranges[0]);
            Assert.Equal(new ReadRange(MemoryArea.PeripheryInput, 0, 262, 2), plan.Ranges[1]);
        }

        [Fact]
        public void Every_address_is_mapped_to_a_range_that_contains_it_regardless_of_input_order()
        {
            var addresses = new[]
            {
            Bit(MemoryArea.Input, 50), Bit(MemoryArea.Output, 3), Bit(MemoryArea.Input, 2),
            new SignalAddress(MemoryArea.Input, 0, 51, null, SignalDataType.Word)
        };
            var plan = new ReadPlanner().Plan(addresses);
            for (var i = 0; i < addresses.Length; i++)
            {
                var r = plan.Ranges[plan.RangeIndexByAddress[i]];
                Assert.Equal(addresses[i].Area, r.Area);
                Assert.True(addresses[i].ByteOffset >= r.StartByte);
                Assert.True(addresses[i].ByteOffset + addresses[i].Length <= r.StartByte + r.Length);
            }
        }

        [Fact]
        public void Empty_input_gives_empty_plan()
        {
            var plan = new ReadPlanner().Plan(Array.Empty<SignalAddress>());
            Assert.Empty(plan.Ranges);
            Assert.Empty(plan.RangeIndexByAddress);
        }

        [Fact]
        public void Eighty_sensors_in_the_input_image_need_one_request()
        {
            var addresses = Enumerable.Range(0, 80).Select(i => Bit(MemoryArea.Input, i / 8, i % 8)).ToArray();
            Assert.Single(new ReadPlanner().Plan(addresses).Ranges);
        }
    }
}
