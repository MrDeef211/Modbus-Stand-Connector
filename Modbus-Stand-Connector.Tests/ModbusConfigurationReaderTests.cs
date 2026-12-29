using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Model;
using System.Net;
#if SERIAL_SUPPORTED
using System.IO.Ports;
#endif
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class ModbusConfigurationReaderTests
{
    [Theory]
    [InlineData("Tcp", ModbusConnectionType.Tcp)]
    [InlineData("Udp", ModbusConnectionType.Udp)]
    [InlineData("RtuOverTcp", ModbusConnectionType.RtuOverTcp)]
    [InlineData("RtuOverUdp", ModbusConnectionType.RtuOverUdp)]
    public void ReadIniConfiguration_ReadsNetworkModbusType(string value, ModbusConnectionType expected)
    {
        string path = CreateConfig(value);
        try
        {
            var configuration = ConfigurationReader.ReadIniConfiguration(path);
            Assert.Equal(expected, configuration.ModbusType);
            Assert.Equal(typeof(Configuration), configuration.GetType());
            Assert.Equal(IPAddress.Loopback, configuration.Stand.IP);
            Assert.Equal(5000, configuration.Stand.Port);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadIniConfiguration_MissingOptionalStandFields_UseDefaultsAndWriteWarnings()
    {
        string path = Path.Combine(Path.GetTempPath(), $"modbus-{Guid.NewGuid():N}.ini");
        File.WriteAllText(path, """
            [Modbus]
            Type = Tcp
            IP = 127.0.0.1
            Port = 502
            ID = 1
            Timeout = 500

            [Stand]
            Type = TM12
            Connection = Tcp
            IP = 127.0.0.1
            Port = 5000

            [Stand.TM12]
            """);
        TextWriter originalOutput = Console.Out;
        using var output = new StringWriter();

        try
        {
            Console.SetOut(output);
            var configuration = ConfigurationReader.ReadIniConfiguration(path);

            Assert.Equal(1251, configuration.Stand.Encoding);
            Assert.Equal(96, configuration.Stand.LineCapacity);
            Assert.Equal(12, configuration.Stand.IndicationsCount);
            Assert.Contains("Предупреждение", output.ToString());
            Assert.Contains("поле 'Encoding'", output.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadIniConfiguration_MissingRequiredModbusField_Throws()
    {
        string path = CreateConfig("Tcp");
        File.WriteAllText(path, File.ReadAllText(path).Replace("ID = 1", ""));

        try
        {
            Assert.Throws<InvalidDataException>(() => ConfigurationReader.ReadIniConfiguration(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadIniConfiguration_TcpStand_RequiresNetworkFields()
    {
        string path = CreateConfig("Tcp");
        File.WriteAllText(path, File.ReadAllText(path).Replace("IP = 127.0.0.1\nPort = 5000", "", StringComparison.Ordinal));

        try
        {
            Assert.Throws<InvalidDataException>(() => ConfigurationReader.ReadIniConfiguration(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadIniConfiguration_InvalidPresentStandField_Throws()
    {
        string path = CreateConfig("Tcp");
        string content = File.ReadAllText(path).Replace("LineCapacity = 96", "LineCapacity = invalid");
        File.WriteAllText(path, content);

        try
        {
            Assert.Throws<InvalidDataException>(() => ConfigurationReader.ReadIniConfiguration(path));
        }
        finally { File.Delete(path); }
    }

#if SERIAL_SUPPORTED
    [Fact]
    public void ReadIniConfiguration_ReadsSerialSettings()
    {
        string path = CreateConfig("Serial", "Serial");
        try
        {
            var configuration = Assert.IsType<SerialConfiguration>(ConfigurationReader.ReadIniConfiguration(path));
            var stand = Assert.IsType<SerialStandConfiguration>(configuration.Stand);
            Assert.Equal("COM1", configuration.ModbusPortName);
            Assert.Equal(9600, configuration.ModbusBaudRate);
            Assert.Equal(StopBits.OnePointFive, configuration.ModbusStopBits);
            Assert.Equal(Parity.Even, configuration.ModbusParity);
            Assert.Equal("COM20", stand.StandPortName);
            Assert.Equal(9600, stand.BaudRate);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadIniConfiguration_SerialModbus_DoesNotRequireNetworkFields()
    {
        string path = CreateConfig("Serial");
        string content = File.ReadAllText(path)
            .Replace("IP = 127.0.0.1\nPort = 502", "", StringComparison.Ordinal);
        File.WriteAllText(path, content);

        try
        {
            var configuration = Assert.IsType<SerialConfiguration>(ConfigurationReader.ReadIniConfiguration(path));
            Assert.Equal(ModbusConnectionType.Serial, configuration.ModbusType);
            Assert.Equal("COM1", configuration.ModbusPortName);
        }
        finally { File.Delete(path); }
    }
#else
    [Fact]
    public void ReadIniConfiguration_SerialOnUnsupportedPlatform_ThrowsExplainedError()
    {
        string path = CreateConfig("Tcp", "Serial");
        try
        {
            var error = Assert.Throws<InvalidDataException>(() => ConfigurationReader.ReadIniConfiguration(path));
            Assert.Contains("только в Windows-сборке", error.Message);
        }
        finally { File.Delete(path); }
    }
#endif

    private static string CreateConfig(string type, string standConnection = "Tcp")
    {
        string path = Path.Combine(Path.GetTempPath(), $"modbus-{Guid.NewGuid():N}.ini");
        File.WriteAllText(path, $$"""
            [Modbus]
            Type = {{type}}
            IP = 127.0.0.1
            Port = 502
            PortName = COM1
            ID = 1
            Timeout = 500
            UseSrc = true
            BaudRate = 9600
            DataBits = 8
            StopBits = 3
            Parity = Even
            Handshake = None

            [Stand]
            Type = TM12
            Connection = {{standConnection}}
            PortName = COM20
            IP = 127.0.0.1
            Port = 5000

            [Stand.TM12]
            BaudRate = 9600
            StopBits = 1
            DataBits = 8
            Parity = None
            FlowControl = None
            Handshake = None
            Encoding = 1251
            LineCapacity = 96
            IndicationsCount = 12
            """);
        return path;
    }
}
