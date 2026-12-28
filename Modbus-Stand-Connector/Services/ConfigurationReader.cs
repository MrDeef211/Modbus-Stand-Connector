using IniParser;
using IniParser.Model;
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
        ModbusConnectionType modbusType = ParseEnum(
            data["Modbus"]["Type"], ModbusConnectionType.Tcp, path, "Modbus", "Type");

        bool modbusUsesNetwork = modbusType is ModbusConnectionType.Tcp or ModbusConnectionType.Udp
            or ModbusConnectionType.RtuOverTcp or ModbusConnectionType.RtuOverUdp;
        IPAddress modbusIp = modbusUsesNetwork
            ? ParseIp(data["Modbus"]["IP"], path, "Modbus", "IP")
            : IPAddress.Loopback;
        int modbusPort = modbusUsesNetwork
            ? ParseInt(data["Modbus"]["Port"], path, "Modbus", "Port")
            : 502;
        string modbusPortName = NullIfWhiteSpace(data["Modbus"]["PortName"]) ?? "COM1";

        int id = ParseInt(data["Modbus"]["ID"], path, "Modbus", "ID");
        if (id is < 1 or > 247)
            throw new InvalidDataException($"В файле '{path}' в блоке [Modbus] поле 'ID' должно содержать число от 1 до 247.");
        int timeout = ParseInt(data["Modbus"]["Timeout"], path, "Modbus", "Timeout");
        bool.TryParse(data["Modbus"]["UseSrc"], out bool useCrc);

        int modbusBaudRate = ParseOptionalInt(data["Modbus"]["BaudRate"], 9600, path, "Modbus", "BaudRate");
        int modbusDataBits = ParseOptionalInt(data["Modbus"]["DataBits"], 8, path, "Modbus", "DataBits");
        Parity modbusParity = ParseEnum(data["Modbus"]["Parity"], Parity.None, path, "Modbus", "Parity");
        Handshake modbusHandshake = ParseEnum(data["Modbus"]["Handshake"], Handshake.None, path, "Modbus", "Handshake");
        StopBits modbusStopBits = ParseStopBits(data["Modbus"]["StopBits"], path, "Modbus");

        string standType = NullIfWhiteSpace(data["Stand"]["Type"])
            ?? throw MissingField(path, "Stand", "Type");
        ConnectionType standConnection = ParseRequiredEnum<ConnectionType>(
            data["Stand"]["Connection"], path, "Stand", "Connection");
        string standBlock = $"Stand.{standType}";

        var stand = new StandConfiguration(
            NullIfWhiteSpace(data["Stand"]["PortName"]),
            ParseOptionalIp(data["Stand"]["IP"]),
            ParseNullableInt(data["Stand"]["Port"]),
            ParseInt(data[standBlock]["BaudRate"], path, standBlock, "BaudRate"),
            ParseInt(data[standBlock]["StopBits"], path, standBlock, "StopBits"),
            ParseInt(data[standBlock]["DataBits"], path, standBlock, "DataBits"),
            ParseRequiredEnum<Parity>(data[standBlock]["Parity"], path, standBlock, "Parity"),
            ParseRequiredEnum<Handshake>(data[standBlock]["Handshake"], path, standBlock, "Handshake"),
            ParseInt(data[standBlock]["Encoding"], path, standBlock, "Encoding"),
            ParseInt(data[standBlock]["LineCapacity"], path, standBlock, "LineCapacity"),
            ParseInt(data[standBlock]["IndicationsCount"], path, standBlock, "IndicationsCount"))
        {
            FlowControl = ParseRequiredEnum<FlowControl>(
                data[standBlock]["FlowControl"], path, standBlock, "FlowControl")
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

    private static int ParseInt(string? value, string path, string section, string field)
    {
        if (!int.TryParse(value, out int result)) throw MissingField(path, section, field);
        return result;
    }

    private static int ParseOptionalInt(string? value, int defaultValue, string path, string section, string field) =>
        string.IsNullOrWhiteSpace(value) ? defaultValue : ParseInt(value, path, section, field);

    private static int? ParseNullableInt(string? value) =>
        int.TryParse(value, out int result) ? result : null;

    private static IPAddress ParseIp(string? value, string path, string section, string field)
    {
        if (!IPAddress.TryParse(value, out IPAddress? result)) throw MissingField(path, section, field);
        return result;
    }

    private static IPAddress? ParseOptionalIp(string? value) =>
        IPAddress.TryParse(value, out IPAddress? result) ? result : null;

    private static TEnum ParseRequiredEnum<TEnum>(string? value, string path, string section, string field)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse(value, true, out TEnum result) || !Enum.IsDefined(result))
            throw MissingField(path, section, field);
        return result;
    }

    private static TEnum ParseEnum<TEnum>(string? value, TEnum defaultValue, string path, string section, string field)
        where TEnum : struct, Enum =>
        string.IsNullOrWhiteSpace(value) ? defaultValue : ParseRequiredEnum<TEnum>(value, path, section, field);

    private static StopBits ParseStopBits(string? value, string path, string section)
    {
        if (string.IsNullOrWhiteSpace(value)) return StopBits.One;
        return value.Trim() switch
        {
            "1" => StopBits.One,
            "2" => StopBits.Two,
            "3" or "1.5" or "1,5" => StopBits.OnePointFive,
            _ => throw new InvalidDataException(
                $"В файле '{path}' в блоке [{section}] поле 'StopBits' должно быть 1, 2 или 3 (1,5).")
        };
    }

    private static InvalidDataException MissingField(string path, string section, string field) =>
        new($"В файле '{path}' в блоке [{section}] отсутствует или записано некорректно обязательное поле '{field}'.");

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
