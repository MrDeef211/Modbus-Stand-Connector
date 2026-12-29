using System.Net;

namespace MSC.Modbus_Slave.Model
{
    public class StandConfiguration
    {
        public IPAddress IP { get; init; }

        public int Port
        {
            get;
            init
            {
                if (value is < 1 or > 65535) throw new ArgumentOutOfRangeException(
                    nameof(Port),
                    "Порт должен быть в диапазоне 1..65535");
                field = value;
            }
        }

        public int Encoding
        {
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(
                    nameof(Encoding),
                    "Кодировка не может быть меньше нуля");
                field = value;
            }
        }

        public int LineCapacity
        {
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(
                    nameof(LineCapacity),
                    "Длина строки не может быть меньше нуля");
                field = value;
            }
        }

        public int IndicationsCount
        {
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(
                    nameof(IndicationsCount),
                    "Количество показателей не может быть меньше нуля");
                field = value;
            }
        }

        public StandConfiguration()
        {
            IP = IPAddress.Loopback;
            Port = 502;
            Encoding = 1251;
            LineCapacity = 96;
            IndicationsCount = 12;
        }
    }
}
