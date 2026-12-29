using Microsoft.Extensions.Logging;
using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Model;
using System.Net.Sockets;

namespace Modbus_Stand_Connector.StandClient;

/// <summary>
/// Клиент терминального протокола стенда через TCP.
/// </summary>
internal sealed class TcpTerminalClient : TerminalClientBase
{
    private readonly StandConfiguration _configuration;
    private readonly Lock _sync = new();
    private TcpClient? _client;

    public TcpTerminalClient(
        IRegisterParser parser,
        StandConfiguration configuration,
        ILogger<TcpTerminalClient>? logger = null)
        : base(parser, configuration, logger)
    {
        _configuration = configuration;
    }

    public override void Start()
    {
        lock (_sync)
        {
            if (_client is not null) return;

            var client = new TcpClient
            {
                ReceiveTimeout = 500,
                SendTimeout = 500
            };

            try
            {
                client.Connect(_configuration.IP, _configuration.Port);
                NetworkStream stream = client.GetStream();
                stream.ReadTimeout = 500;
                stream.WriteTimeout = 500;
                _client = client;
                StartStream(stream, $"{_configuration.IP}:{_configuration.Port}");
            }
            catch
            {
                base.Stop();
                client.Dispose();
                _client = null;
                throw;
            }
        }
    }

    public override void Stop()
    {
        base.Stop();
        lock (_sync)
        {
            _client?.Close();
            _client?.Dispose();
            _client = null;
        }
    }
}
