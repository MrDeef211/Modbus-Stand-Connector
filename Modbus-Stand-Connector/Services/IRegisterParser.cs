using MSC.Modbus_Slave.Connection.ModbusRtu;
using System;
using System.Collections.Generic;
using System.Text;

namespace Modbus_Stand_Connector.Services
{
    internal interface IRegisterParser
    {
        void Parse(string line);

        string Format();
    }
}
