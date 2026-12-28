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

        ModbusConnectionType modbusType = ParseOptionalEnum(
            data["Modbus"]["Type"], defaults.ModbusType, path, "Modbus", "Type");

        bool modbusUsesNetwork = modbusType is ModbusConnectionType.Tcp or ModbusConnectionType.Udp
            or ModbusConnectionType.RtuOverTcp or ModbusConnectionType.RtuOverUdp;
        bool modbusUsesSerial = modbusType == ModbusConnectionType.Serial;

        IPAddress modbusIp = modbusUsesNetwork
            ? ParseRequiredIp(data["Modbus"]["IP"], path, "Modbus", "IP")
            : defaults.IP;
        int modbusPort = modbusUsesNetwork
            ? ParseRequiredInt(data["Modbus"]["Port"], path, "Modbus", "Port")
            : defaults.Port;
        string modbusPortName = modbusUsesSerial
            ? ParseRequiredString(data["Modbus"]["PortName"], path, "Modbus", "PortName")
            : defaults.ModbusPortName;

        int id = ParseRequiredInt(data["Modbus"]["ID"], path, "Modbus", "ID");
        if (id is < 1 or > 247)
            throw new InvalidDataException($"В файле '{path}' в блоке [Modbus] поле 'ID' должно содержать число от 1 до 247.");
        int timeout = ParseRequiredInt(data["Modbus"]["Timeout"], path, "Modbus", "Timeout");
        bool useCrc = ParseOptionalBool(data["Modbus"]["UseSrc"], defaults.UseCRC, path, "Modbus", "UseSrc");

        int modbusBaudRate = modbusUsesSerial
            ? ParseRequiredInt(data["Modbus"]["BaudRate"], path, "Modbus", "BaudRate")
            : defaults.ModbusBaudRate;
        int modbusDataBits = modbusUsesSerial
            ? ParseRequiredInt(data["Modbus"]["DataBits"], path, "Modbus", "DataBits")
            : defaults.ModbusDataBits;
        Parity modbusParity = modbusUsesSerial
            ? ParseRequiredEnum<Parity>(data["Modbus"]["Parity"], path, "Modbus", "Parity")
            : defaults.ModbusParity;
        Handshake modbusHandshake = modbusUsesSerial
            ? ParseRequiredEnum<Handshake>(data["Modbus"]["Handshake"], path, "Modbus", "Handshake")
            : defaults.ModbusHandshake;
        StopBits modbusStopBits = modbusUsesSerial
            ? ParseRequiredStopBits(data["Modbus"]["StopBits"], path, "Modbus")
            : defaults.ModbusStopBits;

        string standType = ParseRequiredString(data["Stand"]["Type"], path, "Stand", "Type");
        ConnectionType standConnection = ParseRequiredEnum<ConnectionType>(
            data["Stand"]["Connection"], path, "Stand", "Connection");
        string standBlock = $"Stand.{standType}";
        StandConfiguration standDefaults = new DefaultStandConfiguration().Get(standType);

        var stand = new StandConfiguration(
            ParseStringOrDefault(data["Stand"]["PortName"], standDefaults.StandPortName, path, "Stand", "PortName"),
            ParseIpOrDefault(data["Stand"]["IP"], standDefaults.IP, path, "Stand", "IP"),
            ParseIntOrDefault(data["Stand"]["Port"], standDefaults.Port, path, "Stand", "Port"),
            ParseIntOrDefault(data[standBlock]["BaudRate"], standDefaults.BaudRate, path, standBlock, "BaudRate"),
            ParseIntOrDefault(data[standBlock]["StopBits"], standDefaults.StopBits, path, standBlock, "StopBits"),
            ParseIntOrDefault(data[standBlock]["DataBits"], standDefaults.DataBits, path, standBlock, "DataBits"),
            ParseEnumOrDefault(data[standBlock]["Parity"], standDefaults.Parity, path, standBlock, "Parity"),
            ParseEnumOrDefault(data[standBlock]["Handshake"], standDefaults.Handshake, path, standBlock, "Handshake"),
            ParseIntOrDefault(data[standBlock]["Encoding"], standDefaults.Encoding, path, standBlock, "Encoding"),
            ParseIntOrDefault(data[standBlock]["LineCapacity"], standDefaults.LineCapacity, path, standBlock, "LineCapacity"),
            ParseIntOrDefault(data[standBlock]["IndicationsCount"], standDefaults.IndicationsCount, path, standBlock, "IndicationsCount"))
        {
            FlowControl = ParseEnumOrDefault(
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

    private static string ParseRequiredString(string? value, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw MissingField(path, section, field);
        return value;
    }

    private static int ParseRequiredInt(string? value, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw MissingField(path, section, field);
        if (!int.TryParse(value, out int result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static IPAddress ParseRequiredIp(string? value, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw MissingField(path, section, field);
        if (!IPAddress.TryParse(value, out IPAddress? result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static TEnum ParseRequiredEnum<TEnum>(string? value, string path, string section, string field)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
            throw MissingField(path, section, field);
        if (!Enum.TryParse(value, true, out TEnum result) || !Enum.IsDefined(result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static TEnum ParseOptionalEnum<TEnum>(
        string? value, TEnum defaultValue, string path, string section, string field)
        where TEnum : struct, Enum =>
        string.IsNullOrWhiteSpace(value)
            ? defaultValue
            : ParseRequiredEnum<TEnum>(value, path, section, field);

    private static bool ParseOptionalBool(
        string? value, bool defaultValue, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return defaultValue;
        if (!bool.TryParse(value, out bool result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static StopBits ParseRequiredStopBits(string? value, string path, string section)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw MissingField(path, section, "StopBits");
        return value.Trim() switch
        {
            "1" => StopBits.One,
            "2" => StopBits.Two,
            "3" or "1.5" or "1,5" => StopBits.OnePointFive,
            _ => throw new InvalidDataException(
                $"В файле '{path}' в блоке [{section}] поле 'StopBits' должно быть 1, 2 или 3 (1,5).")
        };
    }

    private static string ParseStringOrDefault(
        string? value, string defaultValue, string path, string section, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? UseDefault(defaultValue, path, section, field)
            : value;

    private static int ParseIntOrDefault(
        string? value, int defaultValue, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, field);
        if (!int.TryParse(value, out int result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static IPAddress ParseIpOrDefault(
        string? value, IPAddress defaultValue, string path, string section, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, field);
        if (!IPAddress.TryParse(value, out IPAddress? result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static TEnum ParseEnumOrDefault<TEnum>(
        string? value, TEnum defaultValue, string path, string section, string field)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
            return UseDefault(defaultValue, path, section, field);
        if (!Enum.TryParse(value, true, out TEnum result) || !Enum.IsDefined(result))
            throw InvalidField(path, section, field);
        return result;
    }

    private static T UseDefault<T>(T defaultValue, string path, string section, string field)
    {
        Console.WriteLine(
            $"Предупреждение: в файле '{path}' в блоке [{section}] отсутствует или пусто поле '{field}'. " +
            $"Используется значение по умолчанию: {defaultValue}.");
        return defaultValue;
    }

    private static InvalidDataException MissingField(string path, string section, string field) =>
        new($"В файле '{path}' в блоке [{section}] отсутствует обязательное поле '{field}'.");

    private static InvalidDataException InvalidField(string path, string section, string field) =>
        new($"В файле '{path}' в блоке [{section}] поле '{field}' записано некорректно.");
}
