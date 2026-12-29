using Microsoft.Extensions.Logging;
using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Model;
using System.IO.Ports;
using System.Text;

namespace Modbus_Stand_Connector.StandClient;

/// <summary>
/// Клиент терминального протокола стенда через последовательный порт.
/// </summary>
public sealed class SerialTerminalClient : TerminalClientBase
{
    private readonly SerialStandConfiguration _configuration;
    private readonly Lock _sync = new();
    private SerialPort? _port;

    public SerialTerminalClient(
        IRegisterParser parser,
        SerialStandConfiguration configuration,
        ILogger<SerialTerminalClient>? logger = null)
        : base(parser, configuration, logger)
    {
        _configuration = configuration;
    }

    public override void Start()
    {
        lock (_sync)
        {
            if (_port is not null) return;

            var port = new SerialPort(
                _configuration.StandPortName,
                _configuration.BaudRate,
                _configuration.Parity,
                _configuration.DataBits,
                _configuration.StopBits)
            {
                Handshake = _configuration.Handshake,
                Encoding = Encoding.GetEncoding(_configuration.Encoding),
                ReadTimeout = 500,
                WriteTimeout = 500
            };

            try
            {
                port.Open();
                port.DtrEnable = true;
                port.RtsEnable = true;
                _port = port;
                StartStream(port.BaseStream, _configuration.StandPortName);
            }
            catch
            {
                base.Stop();
                port.Dispose();
                _port = null;
                throw;
            }
        }
    }

    public override void Stop()
    {
        base.Stop();
        lock (_sync)
        {
            if (_port?.IsOpen == true) _port.Close();
            _port?.Dispose();
            _port = null;
        }
    }
}
