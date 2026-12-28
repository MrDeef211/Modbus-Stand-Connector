using MSC.Modbus_Slave.Model;
using System.IO.Ports;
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

        private StandConfiguration TM12 => new(
            "COM1",
            IPAddress.Loopback,
            502,
            9600,
            1,
            8,
            Parity.None,
            Handshake.None,
            1251,
            96,
            12
            );

    }
}
