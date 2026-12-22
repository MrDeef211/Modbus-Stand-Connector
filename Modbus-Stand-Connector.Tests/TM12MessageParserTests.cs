using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Registers;
using System.Text;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class TM12MessageParserTests
{
    private static string MakeLine(params string[] fields)
    {
        var sb = new StringBuilder("12:34:56");
        foreach (var f in fields)
            sb.Append(' ').Append(f.PadLeft(6));
        return sb.ToString();
    }

    private static string Twelve(string a, string b) =>
        MakeLine(a, b, "1.00", "2.00", "3.00", "4.00", "5.00", "6.00", "7.00", "8.00", "9.00", "10.00");

    [Fact]
    public void Parse_OkChannels_WritesScaledRegisters()
    {
        var regs = new RegisterBlock(12);
        var parser = new TM12MessageParser(regs);

        parser.Parse(Twelve("23.50", "-5.00"));

        var temp = (short)-500;

        Assert.Equal((ushort)2350, regs[0]);
        Assert.Equal((ushort)temp, regs[1]); // знак сохраняется через short -> ushort
        Assert.Equal((ushort)100, regs[2]);
    }

    [Fact]
    public void Parse_AbsentChannel_Writes0x8000()
    {
        var regs = new RegisterBlock(12);
        var parser = new TM12MessageParser(regs);

        parser.Parse(Twelve("", "1.00"));

        Assert.Equal((ushort)0x8000, regs[0]);
    }

    [Fact]
    public void Format_AfterParse_ReturnsCanonicalLine()
    {
        var regs = new RegisterBlock(12);
        var parser = new TM12MessageParser(regs);

        string line = MakeLine("23.50", "21.00", "", "1.00", "2.00", "3.00",
                               "4.00", "5.00", "6.00", "7.00", "8.00", "9.00");
        parser.Parse(line);

        Assert.Equal(line, parser.Format());
    }

    [Fact]
    public void Parse_ServiceLine_LeavesRegistersUntouched()
    {
        var regs = new RegisterBlock(12);
        var parser = new TM12MessageParser(regs);
        parser.Parse(Twelve("1.00", "2.00"));
        ushort[] before = regs.GetAll();

        parser.Parse("<СЕРВИСНАЯ СТРОКА>");

        Assert.Equal(before, regs.GetAll());
    }

    [Fact]
    public void Parse_Garbage_LeavesRegistersUntouched()
    {
        var regs = new RegisterBlock(12);
        var parser = new TM12MessageParser(regs);
        parser.Parse(Twelve("1.00", "2.00"));
        ushort[] before = regs.GetAll();

        parser.Parse("not a tm12 line at all");
        parser.Parse("12:34:56 abcdef 1.00"); // мусор в поле канала

        Assert.Equal(before, regs.GetAll());
    }
}
