using SensorMap.PLC.Addressing;
using SensorMap.PLC.Pooling;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Tests
{
    /// <summary>Проверки декодирования значений из байтов диапазона.</summary>
    public class ValueDecoderTests
    {

        [Theory]
        [InlineData(0, true)]
        [InlineData(3, false)]
        [InlineData(7, true)]
        public void Bit_is_taken_from_the_right_position(int bit, bool expected)
        {
            byte[] data = { 0b1000_0001 };
            var a = new SignalAddress(MemoryArea.Input, 0, 10, bit, SignalDataType.Bit);
            var v = ValueDecoder.Decode(a, data, 10);
            Assert.Equal(SignalQuality.Good, v.Quality);
            Assert.Equal(expected, v.Value);
        }

        [Fact]
        public void Word_is_big_endian_and_signed()
        {
            byte[] data = { 0x00, 0xFF, 0xFF, 0xFE }; // 255, -2
            var a1 = new SignalAddress(MemoryArea.Memory, 0, 100, null, SignalDataType.Word);
            var a2 = new SignalAddress(MemoryArea.Memory, 0, 102, null, SignalDataType.Word);
            Assert.Equal((short)255, ValueDecoder.Decode(a1, data, 100).Value);
            Assert.Equal((short)-2, ValueDecoder.Decode(a2, data, 100).Value);
        }

        [Fact]
        public void DWord_and_byte()
        {
            byte[] data = { 0x00, 0x01, 0x00, 0x00, 0x7F };
            var d = new SignalAddress(MemoryArea.DataBlock, 1, 0, null, SignalDataType.DWord);
            var b = new SignalAddress(MemoryArea.DataBlock, 1, 4, null, SignalDataType.Byte);
            Assert.Equal(65536, ValueDecoder.Decode(d, data, 0).Value);
            Assert.Equal((byte)0x7F, ValueDecoder.Decode(b, data, 0).Value);
        }

        [Fact]
        public void Word_at_the_end_of_range_fits_but_one_byte_further_is_bad()
        {
            byte[] data = { 1, 2, 3, 4 };
            var ok = new SignalAddress(MemoryArea.Memory, 0, 2, null, SignalDataType.Word);
            var bad = new SignalAddress(MemoryArea.Memory, 0, 3, null, SignalDataType.Word);
            Assert.Equal(SignalQuality.Good, ValueDecoder.Decode(ok, data, 0).Quality);
            Assert.Equal(SignalQuality.Bad, ValueDecoder.Decode(bad, data, 0).Quality);
        }

        [Fact]
        public void Address_before_range_start_is_bad()
        {
            byte[] data = { 1, 2 };
            var a = new SignalAddress(MemoryArea.Input, 0, 4, 0, SignalDataType.Bit);
            var v = ValueDecoder.Decode(a, data, 5);
            Assert.Equal(SignalQuality.Bad, v.Quality);
            Assert.Null(v.Value);
        }
    }
}
