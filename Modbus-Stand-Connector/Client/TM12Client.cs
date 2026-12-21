using Modbus_Stand_Connector.Services;
using Modbus_Stand_Connector.StandClient;
using MSC.Modbus_Slave.Connection;
using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Text.RegularExpressions;

internal class TM12Client(IRegisterParser parser) : IClient
{
    public void Start();
    public void Stop();
    public void Dispose();
}
