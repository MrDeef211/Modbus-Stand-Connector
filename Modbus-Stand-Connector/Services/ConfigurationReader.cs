using MSC.Modbus_Slave.Connection;

namespace Modbus_Stand_Connector.Services
{
    internal class ConfigurationReader
    {
        public static Configuration ReadConfiguration(string? path) => Path.GetExtension(path)?.ToLowerInvariant() switch
        {
            "ini" => ReadIniConfiguration(path!),
            _ => ReadDefaultConfiguration()
        };

        public static Configuration ReadDefaultConfiguration() => new();

        public static Configuration ReadIniConfiguration(string path)
        {
            throw new NotImplementedException();
        }
    }
}
