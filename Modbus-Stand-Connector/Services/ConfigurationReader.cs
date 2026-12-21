using IniParser;
using IniParser.Model;
using MSC.Modbus_Slave.Connection;
using System.Text;

namespace Modbus_Stand_Connector.Services
{
    internal static class ConfigurationReader
    {
        private static Lazy<FileIniDataParser> _iniParser = new(() => new FileIniDataParser());

        public static Configuration ReadConfiguration(string? path) => Path.GetExtension(path)?.ToLowerInvariant() switch
        {
            ".ini" => ReadIniConfiguration(path!),
            _ => ReadDefaultConfiguration()
        };

        public static Configuration ReadDefaultConfiguration() => new();

        public static Configuration ReadIniConfiguration(string path)
        {
            var parser = _iniParser.Value;

            if (!File.Exists(path))
                throw new FileNotFoundException("Файл конфигурации не найден", path);

            IniData data = parser.ReadFile(path, Encoding.UTF8);

            string? ports = data["Modbus"]["Port"];
            string? ids = data["Modbus"]["ID"];
            string? timeouts = data["Modbus"]["Timeout"];
            string? crcs = data["Modbus"]["UseSrc"];

            string? portNames = data["Stand"]["PortName"];


            if (!int.TryParse(ports, out int port))
            {
                throw new InvalidDataException($"В файле '{path}' отсутствует или записано некорректно обязательное поле 'Port'.");
            }

            if (!int.TryParse(ids, out int id))
            {
                throw new InvalidDataException($"В файле '{path}' отсутствует или записано некорректно обязательное поле 'ID'.");
            }

            if (!int.TryParse(timeouts, out int timeout))
            {
                throw new InvalidDataException($"В файле '{path}' отсутствует или записано некорректно обязательное поле 'Timeout'.");
            }

            if (portNames is null)
            {
                throw new InvalidDataException($"В файле '{path}' отсутствует или записано некорректно обязательное поле 'PortName'.");
            }


            return new Configuration(port, (byte)id, timeout, crcs.ToLowerInvariant() == "true", portNames);
        }
    }
}
