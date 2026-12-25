using IniParser;
using IniParser.Model;
using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Model;
using System.IO.Ports;
using System.Net;
using System.Reflection.Emit;
using System.Text;

namespace Modbus_Stand_Connector.Services
{
    internal static class ConfigurationReader
    {
        private static readonly Lazy<FileIniDataParser> _iniParser =
            new(() => new FileIniDataParser());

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
            {
                throw new FileNotFoundException(
                    "Файл конфигурации не найден", path);
            }

            IniData data = _iniParser.Value.ReadFile(path, Encoding.UTF8);

            string? ipS = data["Modbus"]["IP"];
            string? portS = data["Modbus"]["Port"];
            string? idS = data["Modbus"]["ID"];
            string? timeoutS = data["Modbus"]["Timeout"];
            string? crcS = data["Modbus"]["UseSrc"];

            string? typeS = data["Stand"]["Type"];
            string? connectionS = data["Stand"]["Connection"];
            string? portNameS = data["Stand"]["PortName"];
            string? standIPS = data["Stand"]["IP"];
            string? standPortS = data["Stand"]["Port"];



            if (string.IsNullOrWhiteSpace(typeS))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [Stand] отсутствует " +
                    "обязательное поле 'Type'.");
            }

            if (!Enum.TryParse(connectionS, true, out ConnectionType connection) ||
                !Enum.IsDefined(typeof(ConnectionType), connection))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [Stand] отсутствует " +
                    "или записано некорректно обязательное поле 'Connection'.");
            }

            if (string.IsNullOrWhiteSpace(portNameS))
            {
                portNameS = null;
            }

            if (!IPAddress.TryParse(standIPS, out IPAddress? standIP))
            {
                standIP = null;
            }

            if (!int.TryParse(standPortS, out int standPort))
            {
                standPort = -1;
            }

            string standBlock = $"Stand.{typeS}";

            string? baudRateS = data[standBlock]["BaudRate"];
            string? stopBitsS = data[standBlock]["StopBits"];
            string? dataBitsS = data[standBlock]["DataBits"];
            string? parityS = data[standBlock]["Parity"];
            string? flowControlS = data[standBlock]["FlowControl"];
            string? handshakeS = data[standBlock]["Handshake"];
            string? encodingS = data[standBlock]["Encoding"];
            string? lineCapacityS = data[standBlock]["LineCapacity"];

            if (!IPAddress.TryParse(ipS, out IPAddress? ip))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [Modbus] отсутствует " +
                    "или записано некорректно обязательное поле 'IP'.");
            }

            if (!int.TryParse(portS, out int port))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [Modbus] отсутствует " +
                    "или записано некорректно обязательное поле 'Port'.");
            }

            if (!int.TryParse(idS, out int id) || id is < 1 or > 255)
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [Modbus] поле 'ID' " +
                    "должно содержать число от 1 до 255.");
            }

            if (!int.TryParse(timeoutS, out int timeout))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [Modbus] отсутствует " +
                    "или записано некорректно обязательное поле 'Timeout'.");
            }

            if (!int.TryParse(baudRateS, out int baudRate))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'BaudRate'.");
            }

            if (!int.TryParse(stopBitsS, out int stopBits))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'StopBits'.");
            }

            if (!int.TryParse(dataBitsS, out int dataBits))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'DataBits'.");
            }

            if (!int.TryParse(encodingS, out int encoding))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'Encoding'.");
            }

            if (!int.TryParse(lineCapacityS, out int lineCapacity))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'LineCapacity'.");
            }

            if (!Enum.TryParse(parityS, true, out Parity parity) ||
                !Enum.IsDefined(typeof(Parity), parity))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'Parity'.");
            }

            if (!Enum.TryParse(flowControlS, true, out FlowControl flowControl) ||
                !Enum.IsDefined(typeof(FlowControl), flowControl))
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'FlowControl'.");
            }

            if (!Enum.TryParse(handshakeS, true, out Handshake handshake) ||
                !Enum.IsDefined(typeof(Handshake), handshake))  
            {
                throw new InvalidDataException(
                    $"В файле '{path}' в блоке [{standBlock}] отсутствует " +
                    "или записано некорректно обязательное поле 'Handshake'.");
            }

            bool.TryParse(crcS, out bool useCrc);

            var standConfiguration = new StandConfiguration(
                portNameS,
                standIP,
                standPort == -1 ? null : standPort,
                baudRate,
                stopBits,
                dataBits,
                parity,
                handshake,
                encoding,
                lineCapacity)
            {
                FlowControl = flowControl
            };

            return new Configuration(
                ip,
                port,
                (byte)id,
                timeout,
                useCrc,
                typeS,
                connection,
                standConfiguration);
        }
    }
}