using System;
using System.Collections.Generic;
using System.IO.Ports;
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
                    nameof(BaudRate), 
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

        public Parity Parity { get; init; }

         public FlowControl FlowControl { get; init; }

        public StandConfiguration()
        {
            StandPortName = "COM1";
            BaudRate = 9600;
            StopBits = 1;
            DataBits = 8;
            Parity = Parity.None;
            Handshake = Handshake.None;
            Encoding = 1251;
        }

        public StandConfiguration(string standPortName, int baudRate, int stopBits, int dataBits, Parity parity, Handshake handshake, int encoding)
        {
            StandPortName = standPortName;
            BaudRate = baudRate;
            StopBits = stopBits;
            DataBits = dataBits;
            Parity = parity;
            Handshake = handshake;
            Encoding = encoding;
        }
    }
}
