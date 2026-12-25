using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace MSC.Modbus_Slave.Model
{
    public class Configuration
    {
        public IPAddress IP { get; set; }

        public int Port 
        {
            get;
            init
            {
                if (value <= 0) throw new ArgumentOutOfRangeException(nameof(Port), "Порт должен быть больше нуля");
                field = value;
            }
        }

        public byte Id 
        { 
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(nameof(Id), "id не может быть меньше нуля");
                field = value;
            }
        }
        public int Timeout 
        { 
            get;
            init 
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(Timeout), "Таймаут не может быть меньше нуля");
                field = value;
            } 
        }

        public bool UseCRC { get; init; }

        public string StandType
        {
            get;
            init
            {
                if (value == string.Empty) throw new ArgumentOutOfRangeException(nameof(StandType), "Название типа стенда не может быть пустой строкой");
                field = value;
            }
        }

        public StandConfiguration Stand { get; init; }

        public Configuration()
        {
            IP = IPAddress.Loopback;
            Port = 502;
            Id = 1;
            Timeout = 500;
            UseCRC = false;
            StandType = "TM12";
            Stand = new();
        }

        public Configuration(IPAddress ip, int port, byte id, int timeout, bool useCrc, string standType, StandConfiguration stand)
        {
            IP = ip;
            Port = port;
            Timeout = timeout;
            Id = id;
            UseCRC = useCrc;
            StandType = standType;
            Stand = stand;
        }

        public Configuration(IPAddress ip, int port, byte id, TimeSpan timeout, bool useCrc, string standType, StandConfiguration stand) 
            : this(ip, port, id, timeout.Microseconds, useCrc, standType, stand) { }



    }
}
