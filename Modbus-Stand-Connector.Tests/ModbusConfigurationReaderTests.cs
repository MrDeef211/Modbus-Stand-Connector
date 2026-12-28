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
