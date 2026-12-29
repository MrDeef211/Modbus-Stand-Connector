namespace MSC.Modbus_Slave.Model;

/// <summary>Значения настройки FlowControl из serial-конфигурации стенда.</summary>
/// <remarks>Оставлено для совместимости конфигурации; COM-портом управляет Handshake.</remarks>
public enum FlowControl
{
    None,
    Branch,
    Break,
    Call,
    Cond_Branch,
    Meta,
    Next,
    Phi,
    Return,
    Throw
}
