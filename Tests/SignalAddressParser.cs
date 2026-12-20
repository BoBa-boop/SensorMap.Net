using SensorMap.PLC.Addressing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Tests
{
    /// <summary>Проверки разбора адресов, введённых пользователем.</summary>
    public class SignalAddressParserTests
    {
        private static SignalAddress Parse(string text, MemoryArea def = MemoryArea.Input)
        {
            Assert.True(SignalAddressParser.TryParse(text, def, out var a, out var error), error);
            return a;
        }

        [Theory]
        [InlineData("12.3", MemoryArea.Input, 12, 3)]
        [InlineData("12,3", MemoryArea.Input, 12, 3)]
        [InlineData("I12.3", MemoryArea.Input, 12, 3)]
        [InlineData("E12.3", MemoryArea.Input, 12, 3)]
        [InlineData(" e 12 . 3 ", MemoryArea.Input, 12, 3)]
        [InlineData("Q0.1", MemoryArea.Output, 0, 1)]
        [InlineData("A0.1", MemoryArea.Output, 0, 1)]
        [InlineData("M5.0", MemoryArea.Memory, 5, 0)]
        [InlineData("12", MemoryArea.Input, 12, 0)]
        [InlineData(".5", MemoryArea.Input, 0, 5)]
        public void Bit_addresses(string text, MemoryArea area, int offset, int bit)
        {
            var a = Parse(text);
            Assert.Equal(area, a.Area);
            Assert.Equal(offset, a.ByteOffset);
            Assert.Equal(bit, a.BitIndex);
            Assert.Equal(SignalDataType.Bit, a.DataType);
        }

        [Fact]
        public void Plain_address_uses_default_area()
        {
            Assert.Equal(MemoryArea.Output, Parse("3.2", MemoryArea.Output).Area);
        }

        [Fact]
        public void Cyrillic_lookalike_letters_are_accepted()
        {
            // Русские "Е" и "А" вместо латинских E и A.
            Assert.Equal(MemoryArea.Input, Parse("Е1.0").Area);
            Assert.Equal(MemoryArea.Output, Parse("А1.0").Area);
        }

        [Theory]
        [InlineData("DB5.DBX2.1", 5, 2, 1, SignalDataType.Bit)]
        [InlineData("db5.dbw4", 5, 4, null, SignalDataType.Word)]
        [InlineData("DB10.DBB7", 10, 7, null, SignalDataType.Byte)]
        [InlineData("DB1.DBD100", 1, 100, null, SignalDataType.DWord)]
        public void DataBlock_addresses(string text, int db, int offset, int? bit, SignalDataType type)
        {
            var a = Parse(text);
            Assert.Equal(MemoryArea.DataBlock, a.Area);
            Assert.Equal(db, a.DbNumber);
            Assert.Equal(offset, a.ByteOffset);
            Assert.Equal(bit, a.BitIndex);
            Assert.Equal(type, a.DataType);
        }

        [Theory]
        [InlineData("PEW256", MemoryArea.PeripheryInput, 256, SignalDataType.Word)]
        [InlineData("PAW256", MemoryArea.PeripheryOutput, 256, SignalDataType.Word)]
        [InlineData("PIW10", MemoryArea.PeripheryInput, 10, SignalDataType.Word)]
        [InlineData("PQB3", MemoryArea.PeripheryOutput, 3, SignalDataType.Byte)]
        [InlineData("PED8", MemoryArea.PeripheryInput, 8, SignalDataType.DWord)]
        public void Periphery_addresses(string text, MemoryArea area, int offset, SignalDataType type)
        {
            var a = Parse(text);
            Assert.Equal(area, a.Area);
            Assert.Equal(offset, a.ByteOffset);
            Assert.Equal(type, a.DataType);
            Assert.Null(a.BitIndex);
        }

        [Theory]
        [InlineData("MW10", MemoryArea.Memory, 10, SignalDataType.Word)]
        [InlineData("EB4", MemoryArea.Input, 4, SignalDataType.Byte)]
        [InlineData("QD0", MemoryArea.Output, 0, SignalDataType.DWord)]
        public void Sized_area_addresses(string text, MemoryArea area, int offset, SignalDataType type)
        {
            var a = Parse(text);
            Assert.Equal(area, a.Area);
            Assert.Equal(offset, a.ByteOffset);
            Assert.Equal(type, a.DataType);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("abc")]
        [InlineData("12.9")]          // бит больше 7
        [InlineData("DB0.DBX1.0")]    // нет DB с номером 0
        [InlineData("DB5.DBX2")]      // для бита не указан номер
        [InlineData("DB5.DBW2.1")]    // у слова не бывает бита
        [InlineData("MW10.1")]
        [InlineData("PEW")]
        [InlineData("PEX1.0")]        // бит в периферии недопустим
        [InlineData("I99999999999.0")]
        [InlineData("I70000.0")]      // смещение больше 65535
        [InlineData("12.3.4")]
        public void Invalid_addresses_return_error_without_throwing(string text)
        {
            Assert.False(SignalAddressParser.TryParse(text, MemoryArea.Input, out var a, out var error));
            Assert.Equal(default, a);
            Assert.False(string.IsNullOrEmpty(error));
        }

        [Fact]
        public void Null_is_invalid()
        {
            Assert.False(SignalAddressParser.TryParse(null, MemoryArea.Input, out _, out var error));
            Assert.NotNull(error);
        }

        [Fact]
        public void Plain_address_with_datablock_default_is_rejected()
        {
            Assert.False(SignalAddressParser.TryParse("1.0", MemoryArea.DataBlock, out _, out _));
        }

        [Theory]
        [InlineData("E12.3", "I12.3")]
        [InlineData("db5.dbx2.1", "DB5.DBX2.1")]
        [InlineData("pew256", "PEW256")]
        [InlineData("MW10", "MW10")]
        [InlineData("3.2", "I3.2")]
        public void ToString_gives_canonical_form_that_parses_back(string input, string canonical)
        {
            var a = Parse(input);
            Assert.Equal(canonical, a.ToString());
            Assert.Equal(a, Parse(a.ToString()));
        }
    }
}
