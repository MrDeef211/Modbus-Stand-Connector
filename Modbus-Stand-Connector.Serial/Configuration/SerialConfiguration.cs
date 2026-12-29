using System.IO.Ports;

namespace MSC.Modbus_Slave.Model;

/// <summary>
/// Настройки Modbus, необходимые только для последовательного порта.
/// </summary>
public class SerialConfiguration : Configuration
{
    public string ModbusPortName
    {
        get;
        init
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentOutOfRangeException(
                nameof(ModbusPortName),
                "Имя последовательного порта не может быть пустым");
            field = value;
        }
    }

    public int ModbusBaudRate { get; init; }
    public int ModbusDataBits { get; init; }
    public Parity ModbusParity { get; init; }
    public StopBits ModbusStopBits { get; init; }
    public Handshake ModbusHandshake { get; init; }

    public SerialConfiguration()
    {
        ModbusPortName = "COM1";
        ModbusBaudRate = 9600;
        ModbusDataBits = 8;
        ModbusParity = Parity.None;
        ModbusStopBits = StopBits.One;
        ModbusHandshake = Handshake.None;
        Stand = new SerialStandConfiguration();
    }
}
