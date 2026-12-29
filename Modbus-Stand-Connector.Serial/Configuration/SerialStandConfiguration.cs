using System.IO.Ports;

namespace MSC.Modbus_Slave.Model;

/// <summary>
/// Настройки стенда, необходимые только для последовательного порта.
/// </summary>
public class SerialStandConfiguration : StandConfiguration
{
    public string StandPortName
    {
        get;
        init
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentOutOfRangeException(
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
            if (value < 1) throw new ArgumentOutOfRangeException(nameof(BaudRate), "Baud rate не может быть меньше нуля");
            field = value;
        }
    }

    public StopBits StopBits { get; init; }

    public int DataBits
    {
        get;
        init
        {
            if (value < 1) throw new ArgumentOutOfRangeException(nameof(DataBits), "Количество бит данных не может быть меньше нуля");
            field = value;
        }
    }

    public Handshake Handshake { get; init; }

    public Parity Parity { get; init; }

    public FlowControl FlowControl { get; init; }

    public SerialStandConfiguration()
    {
        StandPortName = "COM1";
        BaudRate = 9600;
        StopBits = StopBits.One;
        DataBits = 8;
        Parity = Parity.None;
        Handshake = Handshake.None;
        FlowControl = FlowControl.None;
    }
}
