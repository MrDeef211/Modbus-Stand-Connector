using System;
using System.Collections.Generic;
using System.Text;

namespace MSC.Modbus_Slave.Connection
{
    public class Configuration
    {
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

        public Configuration()
        {
            Port = 502;
            Id = 1;
            Timeout = 200;
            UseCRC = false;
        }

        public Configuration(int port, byte id, int timeout, bool useCrc)
        {
            Port = port;
            Timeout = timeout;
            Id = id;
            UseCRC = useCrc;
        }

        public Configuration(int port, byte id, TimeSpan timeout, bool useCrc) : this(port, id, timeout.Microseconds, useCrc) { }



    }
}
