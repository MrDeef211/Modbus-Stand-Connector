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
            Assert.Equal(expected == ModbusConnectionType.Serial ? StopBits.OnePointFive : StopBits.One, configuration.ModbusStopBits);
            Assert.Equal(expected == ModbusConnectionType.Serial ? Parity.Even : Parity.None, configuration.ModbusParity);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadIniConfiguration_MissingStandFields_UseDefaultsAndWriteWarnings()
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
            Connection = Serial

            [Stand.TM12]
            """);
        TextWriter originalOutput = Console.Out;
        using var output = new StringWriter();

        try
        {
            Console.SetOut(output);
            var configuration = ConfigurationReader.ReadIniConfiguration(path);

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
    public void ReadIniConfiguration_SerialConnection_DoesNotRequireNetworkFields()
    {
        string path = CreateConfig("Serial");
        string content = File.ReadAllText(path)
            .Replace("IP = 127.0.0.1", "")
            .Replace("Port = 502", "");
        File.WriteAllText(path, content);

        try
        {
            var configuration = ConfigurationReader.ReadIniConfiguration(path);
            Assert.Equal(ModbusConnectionType.Serial, configuration.ModbusType);
            Assert.Equal("COM1", configuration.ModbusPortName);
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
            BaudRate = 9600
            DataBits = 8
            StopBits = 3
            Parity = Even
            Handshake = None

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
