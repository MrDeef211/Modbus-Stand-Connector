using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Net;
using System.Reflection.Emit;
using System.Text;

namespace MSC.Modbus_Slave.Model
{
    public class StandConfiguration
    {
        public string StandPortName
        {
            get;
            init
            {
                if (value == string.Empty) throw new ArgumentOutOfRangeException(
                    nameof(StandPortName), 
                    "Название порта не может быть пустой строкой");
                field = value;
            }
        }

        public IPAddress IP {  get; init; }

        public int Port
        {
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(
                    nameof(Port),
                    "Порт не может быть меньше нуля");
                field = value;
            }
        }

        public int BaudRate
        {
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(
                    nameof(BaudRate), 
                    "Baud rate не может быть меньше нуля");
                field = value;
            }
        }

        public int StopBits
        {
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(
                    nameof(StopBits), 
                    "Количество стоповых бит не может быть меньше нуля");
                field = value;
            }
        }

        public int DataBits
        {
            get;
            init
            {
                if (value < 1) throw new ArgumentOutOfRangeException(
                    nameof(DataBits),
                    "Количество бит данных не может быть меньше нуля");
                field = value;
            }
        }

        public Handshake Handshake { get; set; }

        public Parity Parity { get; init; }

        public FlowControl FlowControl { get; init; }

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
            StandPortName = "COM1";
            IP = IPAddress.Loopback;
            Port = 502;
            BaudRate = 9600;
            StopBits = 1;
            DataBits = 8;
            Parity = Parity.None;
            Handshake = Handshake.None;
            Encoding = 1251;
            LineCapacity = 96;
            IndicationsCount = 12;
        }

        public StandConfiguration(
            string? standPortName, 
            IPAddress? address,
            int? port,
            int baudRate, 
            int stopBits, 
            int dataBits, 
            Parity parity, 
            Handshake handshake, 
            int? encoding, 
            int? lineCapacity,
            int indicationsCount)
        {
            StandPortName = standPortName ?? "COM1";
            IP = address ?? IPAddress.Loopback;
            Port = port ?? 502;
            BaudRate = baudRate;
            StopBits = stopBits;
            DataBits = dataBits;
            Parity = parity;
            Handshake = handshake;
            Encoding = encoding ?? 1251;
            LineCapacity = lineCapacity ?? 96;
            IndicationsCount = indicationsCount;
        }
    }
}
