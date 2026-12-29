using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Model;
using System.Net;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class ConfigurationTests
{
    [Fact]
    public void Defaults_AreExpected()
    {
        var c = new Configuration();
        Assert.Equal(502, c.Port);
        Assert.Equal((byte)1, c.Id);
        Assert.Equal(500, c.Timeout);
        Assert.False(c.UseCRC);
        Assert.Equal(ConnectionType.Tcp, c.ConnectionType);
        Assert.Equal(IPAddress.Loopback, c.Stand.IP);
        Assert.Equal(502, c.Stand.Port);
    }

    [Fact]
    public void Port_Zero_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Configuration { Port = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new Configuration(IPAddress.Loopback, -1, 1, 200, false, "TM12", ConnectionType.Tcp, new()));
    }

    [Fact]
    public void Id_Zero_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Configuration { Id = 0 });
    }

    [Fact]
    public void Timeout_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Configuration { Timeout = -1 });
    }

#if SERIAL_SUPPORTED
    [Fact]
    public void StandPortName_Empty_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SerialStandConfiguration { StandPortName = "" });
    }
#endif
}
