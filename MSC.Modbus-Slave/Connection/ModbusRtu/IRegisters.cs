namespace MSC.Modbus_Slave.Connection.ModbusRtu;


public interface IRegisters
{
    /// <summary>Количество регистров в блоке.</summary>
    int Count { get; }

    /// <summary>Чтение/запись одного регистра по индексу.</summary>
    ushort this[int index] { get; set; }

    /// <summary>Атомарный снимок всех регистров (возвращается копия).</summary>
    ushort[] GetAll();

    /// <summary>Атомарная запись всех регистров разом. Длина values должна равняться Count.</summary>
    void SetAll(ReadOnlySpan<ushort> values);
}
