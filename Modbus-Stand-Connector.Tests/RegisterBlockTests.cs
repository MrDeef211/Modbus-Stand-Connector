using MSC.Modbus_Slave.Registers;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class RegisterBlockTests
{
    [Fact]
    public void Ctor_NonPositiveCount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RegisterBlock(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RegisterBlock(-3));
    }

    [Fact]
    public void Count_ReturnsLength()
    {
        Assert.Equal(12, new RegisterBlock(12).Count);
    }

    [Fact]
    public void Indexer_GetSet_Works()
    {
        var rb = new RegisterBlock(12);
        rb[3] = 0xABCD;
        Assert.Equal((ushort)0xABCD, rb[3]);
    }

    [Fact]
    public void GetAll_ReturnsCopy_NotLiveView()
    {
        var rb = new RegisterBlock(12);
        rb[0] = 111;
        ushort[] snap = rb.GetAll();
        snap[0] = 999;
        Assert.Equal((ushort)111, rb[0]);
    }

    [Fact]
    public void SetAll_WritesAllRegisters()
    {
        var rb = new RegisterBlock(4);
        rb.SetAll(new ushort[] { 1, 2, 3, 4 });
        Assert.Equal(new ushort[] { 1, 2, 3, 4 }, rb.GetAll());
    }

    [Fact]
    public void SetAll_WrongLength_Throws()
    {
        var rb = new RegisterBlock(12);
        Assert.Throws<ArgumentException>(() => rb.SetAll(new ushort[11]));
        Assert.Throws<ArgumentException>(() => rb.SetAll(new ushort[13]));
    }

    [Fact]
    public void ConcurrentAccess_AllWritesVisible()
    {
        var rb = new RegisterBlock(12);
        Parallel.For(0, 12, i => rb[i] = (ushort)(i * 10));
        ushort[] all = rb.GetAll();
        for (int i = 0; i < 12; i++)
            Assert.Equal((ushort)(i * 10), all[i]);
    }
}
