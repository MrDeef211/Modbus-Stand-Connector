namespace Modbus_Stand_Connector.Services;

public interface IRegisterParser
{
    void Parse(string line);

    string Format();
}
