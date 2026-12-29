using MSC.Modbus_Slave.Model;
using System.Net;

namespace Modbus_Stand_Connector.Configurations
{
    internal class DefaultStandConfiguration
    {
        public StandConfiguration Get(string stand) =>
            stand switch
            {
                "TM12" => TM12,
                _ => throw new ArgumentException($"Неизвестный стенд: {stand}", nameof(stand))
            };

        private static StandConfiguration TM12 => new()
        {
            IP = IPAddress.Loopback,
            Port = 502,
            Encoding = 1251,
            LineCapacity = 96,
            IndicationsCount = 12
        };
    }
}
