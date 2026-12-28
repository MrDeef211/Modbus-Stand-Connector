using IniParser;
using IniParser.Model;
using Modbus_Stand_Connector.Configurations;
using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Model;
using System.IO.Ports;
using System.Net;
using System.Text;

namespace Modbus_Stand_Connector.Services;

internal static class ConfigurationReader
{
    private static readonly Lazy<FileIniDataParser> IniParser = new(() => new FileIniDataParser());

    public static Configuration ReadConfiguration(string? path) =>
        Path.GetExtension(path)?.ToLowerInvariant() switch
        {
            ".ini" => ReadIniConfiguration(path!),
            _ => ReadDefaultConfiguration()
        };

    public static Configuration ReadDefaultConfiguration() => new();

    public static Configuration ReadIniConfiguration(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Файл конфигурации не найден", path);

        IniData data = IniParser.Value.ReadFile(path, Encoding.UTF8);
        Configuration defaults = ReadDefaultConfiguration();

        ModbusConnectionType modbusType = ParseEnum(
            data["Modbus"]["Type"], defaults.ModbusType, path, "Modbus", "Type");

        bool modbusUsesNetwork = modbusType is ModbusConnectionType.Tcp or ModbusConnectionType.Udp
            or ModbusConnectionType.RtuOverTcp or ModbusConnectionType.RtuOverUdp;
        IPAddress modbusIp = modbusUsesNetwork
            ? ParseIp(data["Modbus"]["IP"], defaults.IP, path, "Modbus", "IP")
            : defaults.IP;
        int modbusPort = modbusUsesNetwork
            ? ParseInt(data["Modbus"]["Port"], defaults.Port, path, "Modbus", "Port")
            : defaults.Port;
        string modbusPortName = ParseString(
            data["Modbus"]["PortName"], defaults.ModbusPortName, path, "Modbus", "PortName");

        int id = ParseInt(data["Modbus"]["ID"], defaults.Id, path, "Modbus", "ID");
        if (id is < 1 or > 247)
            throw new InvalidDataException($"В файле '{path}' в блоке [Modbus] поле 'ID' должно содержать число от 1 до 247.");
        int timeout = ParseInt(data["Modbus"]["Timeout"], defaults.Timeout, path, "Modbus", "Timeout");
        bool useCrc = ParseBool(data["Modbus"]["UseSrc"], defaults.UseCRC, path, "Modbus", "UseSrc");

        int modbusBaudRate = ParseInt(
            data["Modbus"]["BaudRate"], defaults.ModbusBaudRate, path, "Modbus", "BaudRate");
        int modbusDataBits = ParseInt(
            data["Modbus"]["DataBits"], defaults.ModbusDataBits, path, "Modbus", "DataBits");
        Parity modbusParity = ParseEnum(
            data["Modbus"]["Parity"], defaults.ModbusParity, path, "Modbus", "Parity");
        Handshake modbusHandshake = ParseEnum(
            data["Modbus"]["Handshake"], defaults.ModbusHandshake, path, "Modbus", "Handshake");
        StopBits modbusStopBits = ParseStopBits(
            data["Modbus"]["StopBits"], defaults.ModbusStopBits, path, "Modbus");

        string standType = ParseString(
            data["Stand"]["Type"], defaults.StandType, path, "Stand", "Type");
        ConnectionType standConnection = ParseEnum(
            data["Stand"]["Connection"], defaults.ConnectionType, path, "Stand", "Connection");
        string standBlock = $"Stand.{standType}";
        StandConfiguration standDefaults = new DefaultStandConfiguration().Get(standType);

        var stand = new StandConfiguration(
            ParseString(data["Stand"]["PortName"], standDefaults.StandPortName, path, "Stand", "PortName"),
            ParseIp(data["Stand"]["IP"], standDefaults.IP, path, "Stand", "IP"),
            ParseInt(data["Stand"]["Port"], standDefaults.Port, path, "Stand", "Port"),
            ParseInt(data[standBlock]["BaudRate"], standDefaults.BaudRate, path, standBlock, "BaudRate"),
            ParseInt(data[standBlock]["StopBits"], standDefaults.StopBits, path, standBlock, "StopBits"),
            ParseInt(data[standBlock]["DataBits"], standDefaults.DataBits, path, standBlock, "DataBits"),
            ParseEnum(data[standBlock]["Parity"], standDefaults.Parity, path, standBlock, "Parity"),
            ParseEnum(data[standBlock]["Handshake"], standDefaults.Handshake, path, standBlock, "Handshake"),
            ParseInt(data[standBlock]["Encoding"], standDefaults.Encoding, path, standBlock, "Encoding"),
            ParseInt(data[standBlock]["LineCapacity"], standDefaults.LineCapacity, path, standBlock, "LineCapacity"),
            ParseInt(data[standBlock]["IndicationsCount"], standDefaults.IndicationsCount, path, standBlock, "IndicationsCount"))
        {
            FlowControl = ParseEnum(
                data[standBlock]["FlowControl"], standDefaults.FlowControl, path, standBlock, "FlowControl")
        };

        return new Configuration
        {
            IP = modbusIp,
            Port = modbusPort,
            Id = (byte)id,
            Timeout = timeout,
            UseCRC = useCrc,
            ModbusType = modbusType,
            ModbusPortName = modbusPortName,
            ModbusBaudRate = modbusBaudRate,
            ModbusDataBits = modbusDataBits,
            ModbusParity = modbusParity,
            ModbusStopBits = modbusStopBits,
            ModbusHandshake = modbusHandshake,
            StandType = standType,
            ConnectionType = standConnection,
            Stand = stand
        };
    }

    private static string ParseString(
        string? value, string defaultValue, string path, string section, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? UseDefault(defaultValue, path, section, field)
            : value;

    private static int ParseInt(
        string? value, int defaultValue, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, field);
        if (!int.TryParse(value, out int result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static bool ParseBool(
        string? value, bool defaultValue, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, field);
        if (!bool.TryParse(value, out bool result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static IPAddress ParseIp(
        string? value, IPAddress defaultValue, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, field);
        if (!IPAddress.TryParse(value, out IPAddress? result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static TEnum ParseEnum<TEnum>(
        string? value, TEnum defaultValue, string path, string section, string field)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, field);
        if (!Enum.TryParse(value, true, out TEnum result) || !Enum.IsDefined(result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static StopBits ParseStopBits(
        string? value, StopBits defaultValue, string path, string section)
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, "StopBits");
        return value.Trim() switch
        {
            "1" => StopBits.One,
            "2" => StopBits.Two,
            "3" or "1.5" or "1,5" => StopBits.OnePointFive,
            _ => throw new InvalidDataException(
                $"В файле '{path}' в блоке [{section}] поле 'StopBits' должно быть 1, 2 или 3 (1,5).")
        };
    }

    private static T UseDefault<T>(T defaultValue, string path, string section, string field)
    {
        Console.WriteLine(
            $"Предупреждение: в файле '{path}' в блоке [{section}] отсутствует или пусто поле '{field}'. " +
            $"Используется значение по умолчанию: {defaultValue}.");
        return defaultValue;
    }

    private static InvalidDataException InvalidField(string path, string section, string field) =>
        new($"В файле '{path}' в блоке [{section}] поле '{field}' записано некорректно.");
}
