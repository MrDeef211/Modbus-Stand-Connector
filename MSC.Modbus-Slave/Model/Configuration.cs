using MSC.Modbus_Slave.Connection;
using System;
using System.Collections.Generic;
using System.Net;
using System.IO.Ports;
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
                if (value is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(Port), "Порт должен быть в диапазоне 1..65535");
                field = value;
            }
        }

        public byte Id
        {
            get;
            init
            {
                if (value is < 1 or > 247) throw new ArgumentOutOfRangeException(nameof(Id), "ID должен быть в диапазоне 1..247");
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

        public ModbusConnectionType ModbusType { get; init; }

        public string ModbusPortName
        {
            get;
            init
            {
                if (string.IsNullOrWhiteSpace(value)) throw new ArgumentOutOfRangeException(nameof(ModbusPortName), "Имя последовательного порта не может быть пустым");
                field = value;
            }
        } = "COM1";

        public int ModbusBaudRate { get; init; }
        public int ModbusDataBits { get; init; }
        public Parity ModbusParity { get; init; }
        public StopBits ModbusStopBits { get; init; }
        public Handshake ModbusHandshake { get; init; }

        public string StandType
        {
            get;
            init
            {
                if (value == string.Empty) throw new ArgumentOutOfRangeException(nameof(StandType), "Название типа стенда не может быть пустой строкой");
                field = value;
            }
        }

        public ConnectionType ConnectionType { get; init; }

        public StandConfiguration Stand { get; init; }

        public Configuration()
        {
            ConnectionType = ConnectionType.Serial;
            IP = IPAddress.Loopback;
            Port = 502;
            Id = 1;
            Timeout = 500;
            UseCRC = false;
            ModbusType = ModbusConnectionType.Tcp;
            ModbusPortName = "COM1";
            ModbusBaudRate = 9600;
            ModbusDataBits = 8;
            ModbusParity = Parity.None;
            ModbusStopBits = StopBits.One;
            ModbusHandshake = Handshake.None;
            StandType = "TM12";
            Stand = new();
        }

        public Configuration(IPAddress ip, int port, byte id, int timeout, bool useCrc, string standType, ConnectionType connectionType, StandConfiguration stand)
        {
            IP = ip;
            Port = port;
            Timeout = timeout;
            Id = id;
            UseCRC = useCrc;
            StandType = standType;
            ConnectionType = connectionType;
            Stand = stand;
        }
    }
}
