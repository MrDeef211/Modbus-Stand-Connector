using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Connection;
using System.IO.Ports;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class ModbusConfigurationReaderTests
{
    [Theory]
    [InlineData("Tcp", ModbusConnectionType.Tcp)]
    [InlineData("Udp", ModbusConnectionType.Udp)]
    [InlineData("Serial", ModbusConnectionType.Serial)]
    [InlineData("RtuOverTcp", ModbusConnectionType.RtuOverTcp)]
    [InlineData("RtuOverUdp", ModbusConnectionType.RtuOverUdp)]
    public void ReadIniConfiguration_ReadsModbusType(string value, ModbusConnectionType expected)
    {
        string path = CreateConfig(value);
        try
        {
            var configuration = ConfigurationReader.ReadIniConfiguration(path);
            Assert.Equal(expected, configuration.ModbusType);
            Assert.Equal("COM1", configuration.ModbusPortName);
            Assert.Equal(9600, configuration.ModbusBaudRate);
            Assert.Equal(StopBits.OnePointFive, configuration.ModbusStopBits);
            Assert.Equal(Parity.Even, configuration.ModbusParity);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadIniConfiguration_MissingFields_UseDefaultsAndWriteWarnings()
    {
        string path = Path.Combine(Path.GetTempPath(), $"modbus-{Guid.NewGuid():N}.ini");
        File.WriteAllText(path, "[Modbus]\n\n[Stand]\n\n[Stand.TM12]\n");
        TextWriter originalOutput = Console.Out;
        using var output = new StringWriter();

        try
        {
            Console.SetOut(output);
            var configuration = ConfigurationReader.ReadIniConfiguration(path);

            Assert.Equal(ModbusConnectionType.Tcp, configuration.ModbusType);
            Assert.Equal(502, configuration.Port);
            Assert.Equal((byte)1, configuration.Id);
            Assert.Equal(500, configuration.Timeout);
            Assert.False(configuration.UseCRC);
            Assert.Equal("TM12", configuration.StandType);
            Assert.Equal(ConnectionType.Serial, configuration.ConnectionType);
            Assert.Equal("COM1", configuration.Stand.StandPortName);
            Assert.Equal(System.Net.IPAddress.Loopback, configuration.Stand.IP);
            Assert.Equal(502, configuration.Stand.Port);
            Assert.Equal(9600, configuration.Stand.BaudRate);
            Assert.Equal(1251, configuration.Stand.Encoding);
            Assert.Equal(96, configuration.Stand.LineCapacity);
            Assert.Equal(12, configuration.Stand.IndicationsCount);
            Assert.Contains("Предупреждение", output.ToString());
            Assert.Contains("поле 'PortName'", output.ToString());
            Assert.Contains("поле 'Encoding'", output.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadIniConfiguration_InvalidPresentField_Throws()
    {
        string path = CreateConfig("Tcp");
        string content = File.ReadAllText(path).Replace("BaudRate = 9600", "BaudRate = invalid");
        File.WriteAllText(path, content);

        try
        {
            Assert.Throws<InvalidDataException>(() => ConfigurationReader.ReadIniConfiguration(path));
        }
        finally { File.Delete(path); }
    }

    private static string CreateConfig(string type)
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
            StopBits = 3
            Parity = Even

            [Stand]
            Type = TM12
            Connection = Serial
            PortName = COM20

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
