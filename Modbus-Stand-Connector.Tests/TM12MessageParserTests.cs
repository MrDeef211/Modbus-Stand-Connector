using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;
using System.Text;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class TM12MessageParserTests
{
    private const int RegistersCount = 48;

    private static string MakeLine(params string[] fields)
    {
        var sb = new StringBuilder("12:34:56");
        foreach (var f in fields)
            sb.Append(' ').Append(f.PadLeft(6));
        return sb.ToString();
    }

    private static string Twelve(string a, string b) =>
        MakeLine(a, b, "1.00", "2.00", "3.00", "4.00", "5.00",
                 "6.00", "7.00", "8.00", "9.00", "10.00");

    private static double ReadDouble(IRegisters registers, int channel)
    {
        Span<byte> bytes = stackalloc byte[8];

        for (int i = 0; i < 4; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(
                bytes.Slice(i * 2, 2),
                registers[channel * 4 + i]);
        }

        return BinaryPrimitives.ReadDoubleBigEndian(bytes);
    }

    [Fact]
    public void Parse_OkChannels_WritesDoubleBigEndianRegisters()
    {
        var regs = new RegisterBlock(RegistersCount);
        var parser = new TM12MessageParser(regs);

        parser.Parse(Twelve("23.50", "-5.00"));

        Assert.Equal(
            new ushort[] { 0x4037, 0x8000, 0x0000, 0x0000 },
            regs.GetAll().AsSpan(0, 4).ToArray());

        Assert.Equal(
            new ushort[] { 0xC014, 0x0000, 0x0000, 0x0000 },
            regs.GetAll().AsSpan(4, 4).ToArray());

        Assert.Equal(1.0, ReadDouble(regs, 2));
        Assert.Equal(10.0, ReadDouble(regs, 11));
    }

    [Fact]
    public void Parse_AbsentChannel_WritesNaN()
    {
        var regs = new RegisterBlock(RegistersCount);
        var parser = new TM12MessageParser(regs);

        parser.Parse(Twelve("", "1.00"));

        Assert.True(double.IsNaN(ReadDouble(regs, 0)));
        Assert.Equal(1.0, ReadDouble(regs, 1));
    }

    [Fact]
    public void Parse_ErrorChannel_PreservesPreviousValue()
    {
        var regs = new RegisterBlock(RegistersCount);
        var parser = new TM12MessageParser(regs);

        parser.Parse(Twelve("23.50", "1.00"));
        ushort[] before = regs.GetAll().AsSpan(0, 4).ToArray();

        parser.Parse(Twelve("******", "2.00"));

        Assert.Equal(before, regs.GetAll().AsSpan(0, 4).ToArray());
        Assert.Equal(2.0, ReadDouble(regs, 1));
    }

    [Fact]
    public void Format_AfterParse_ReturnsCanonicalLine()
    {
        var regs = new RegisterBlock(RegistersCount);
        var parser = new TM12MessageParser(regs);

        string line = MakeLine(
            "23.50", "21.00", "", "1.00", "2.00", "3.00",
            "4.00", "5.00", "6.00", "7.00", "8.00", "9.00");

        parser.Parse(line);

        Assert.Equal(line, parser.Format());
    }

    [Fact]
    public void Parse_ServiceLine_LeavesRegistersUntouched()
    {
        var regs = new RegisterBlock(RegistersCount);
        var parser = new TM12MessageParser(regs);

        parser.Parse(Twelve("1.00", "2.00"));
        ushort[] before = regs.GetAll();

        parser.Parse("<СЕРВИСНАЯ СТРОКА>");

        Assert.Equal(before, regs.GetAll());
    }

    [Fact]
    public void Parse_Garbage_LeavesRegistersUntouched()
    {
        var regs = new RegisterBlock(RegistersCount);
        var parser = new TM12MessageParser(regs);

        parser.Parse(Twelve("1.00", "2.00"));
        ushort[] before = regs.GetAll();

        parser.Parse("not a tm12 line at all");
        parser.Parse("12:34:56 abcdef 1.00");

        Assert.Equal(before, regs.GetAll());
    }
}