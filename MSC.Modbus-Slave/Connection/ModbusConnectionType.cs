namespace MSC.Modbus_Slave.Connection;

/// <summary>Транспорт и формат кадров Modbus slave.</summary>
public enum ModbusConnectionType
{
    /// <summary>Modbus TCP: MBAP поверх TCP.</summary>
    Tcp,

    /// <summary>Modbus UDP: MBAP поверх UDP.</summary>
    Udp,

    /// <summary>Modbus RTU через последовательный порт.</summary>
    Serial,

    /// <summary>Сырые RTU-кадры поверх TCP, без MBAP.</summary>
    RtuOverTcp,

    /// <summary>Сырые RTU-кадры поверх UDP, без MBAP.</summary>
    RtuOverUdp
}
