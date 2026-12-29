#if SERIAL_SUPPORTED
using IniParser.Model;
using MSC.Modbus_Slave.Model;
using System.IO.Ports;

namespace Modbus_Stand_Connector.Services;

internal static partial class ConfigurationReader
{
    private static SerialConfiguration CreateSerialConfiguration(
        IniData data,
        string path,
        Configuration configuration)
    {
        var serialDefaults = new SerialConfiguration();
        var standDefaults = new SerialStandConfiguration();
        string standBlock = $"Stand.{configuration.StandType}";
        bool modbusUsesSerial = configuration.ModbusType == MSC.Modbus_Slave.Connection.ModbusConnectionType.Serial;
        bool standUsesSerial = configuration.ConnectionType == MSC.Modbus_Slave.Connection.ConnectionType.Serial;

        var stand = new SerialStandConfiguration
        {
            IP = configuration.Stand.IP,
            Port = configuration.Stand.Port,
            Encoding = configuration.Stand.Encoding,
            LineCapacity = configuration.Stand.LineCapacity,
            IndicationsCount = configuration.Stand.IndicationsCount,
            StandPortName = standUsesSerial
                ? ParseStringOrDefault(data["Stand"]["PortName"], standDefaults.StandPortName, path, "Stand", "PortName")
                : standDefaults.StandPortName,
            BaudRate = standUsesSerial
                ? ParseIntOrDefault(data[standBlock]["BaudRate"], standDefaults.BaudRate, path, standBlock, "BaudRate")
                : standDefaults.BaudRate,
            StopBits = standUsesSerial
                ? ParseStopBitsOrDefault(data[standBlock]["StopBits"], standDefaults.StopBits, path, standBlock)
                : standDefaults.StopBits,
            DataBits = standUsesSerial
                ? ParseIntOrDefault(data[standBlock]["DataBits"], standDefaults.DataBits, path, standBlock, "DataBits")
                : standDefaults.DataBits,
            Parity = standUsesSerial
                ? ParseEnumOrDefault(data[standBlock]["Parity"], standDefaults.Parity, path, standBlock, "Parity")
                : standDefaults.Parity,
            Handshake = standUsesSerial
                ? ParseEnumOrDefault(data[standBlock]["Handshake"], standDefaults.Handshake, path, standBlock, "Handshake")
                : standDefaults.Handshake,
            FlowControl = standUsesSerial
                ? ParseEnumOrDefault(data[standBlock]["FlowControl"], standDefaults.FlowControl, path, standBlock, "FlowControl")
                : standDefaults.FlowControl
        };

        return new SerialConfiguration
        {
            IP = configuration.IP,
            Port = configuration.Port,
            Id = configuration.Id,
            Timeout = configuration.Timeout,
            UseCRC = configuration.UseCRC,
            ModbusType = configuration.ModbusType,
            StandType = configuration.StandType,
            ConnectionType = configuration.ConnectionType,
            Stand = stand,
            ModbusPortName = modbusUsesSerial
                ? ParseRequiredString(data["Modbus"]["PortName"], path, "Modbus", "PortName")
                : serialDefaults.ModbusPortName,
            ModbusBaudRate = modbusUsesSerial
                ? ParseRequiredInt(data["Modbus"]["BaudRate"], path, "Modbus", "BaudRate")
                : serialDefaults.ModbusBaudRate,
            ModbusDataBits = modbusUsesSerial
                ? ParseRequiredInt(data["Modbus"]["DataBits"], path, "Modbus", "DataBits")
                : serialDefaults.ModbusDataBits,
            ModbusParity = modbusUsesSerial
                ? ParseRequiredEnum<Parity>(data["Modbus"]["Parity"], path, "Modbus", "Parity")
                : serialDefaults.ModbusParity,
            ModbusHandshake = modbusUsesSerial
                ? ParseRequiredEnum<Handshake>(data["Modbus"]["Handshake"], path, "Modbus", "Handshake")
                : serialDefaults.ModbusHandshake,
            ModbusStopBits = modbusUsesSerial
                ? ParseRequiredStopBits(data["Modbus"]["StopBits"], path, "Modbus")
                : serialDefaults.ModbusStopBits
        };
    }

    private static StopBits ParseRequiredStopBits(string? value, string path, string section)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw MissingField(path, section, "StopBits");
        return ParseStopBits(value, path, section);
    }

    private static StopBits ParseStopBitsOrDefault(
        string? value, StopBits defaultValue, string path, string section) =>
        string.IsNullOrWhiteSpace(value)
            ? UseDefault(defaultValue, path, section, "StopBits")
            : ParseStopBits(value, path, section);

    private static StopBits ParseStopBits(string value, string path, string section) =>
        value.Trim() switch
        {
            "1" => StopBits.One,
            "2" => StopBits.Two,
            "3" or "1.5" or "1,5" => StopBits.OnePointFive,
            _ => throw new InvalidDataException(
                $"В файле '{path}' в блоке [{section}] поле 'StopBits' должно быть 1, 2 или 3 (1,5).")
        };
}
#endif
