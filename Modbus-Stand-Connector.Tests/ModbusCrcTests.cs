using MSC.Modbus_Slave.Connection.ModbusBase;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class ModbusCrcTests
{
    [Fact]
    public void KnownVector_010402FFFF_Gives80B8()
    {
        var data = new byte[] { 0x01, 0x04, 0x02, 0xFF, 0xFF };
        Assert.Equal((ushort)0x80B8, ModbusCrc.Calc(data));
    }

    [Fact]
    public void FrameIncludingCrc_YieldsZero()
    {
        var frame = new byte[] { 0x01, 0x04, 0x02, 0xFF, 0xFF, 0xB8, 0x80 };
        Assert.Equal((ushort)0x0000, ModbusCrc.Calc(frame));
    }

    [Fact]
    public void EmptyInput_ReturnsSeed()
    {
        Assert.Equal((ushort)0xFFFF, ModbusCrc.Calc(ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public void SingleByte_01_Gives807E()
    {
        Assert.Equal((ushort)0x807E, ModbusCrc.Calc(new byte[] { 0x01 }));
    }
}
