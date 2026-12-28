using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MSC.Modbus_Slave.Connection.ModbusBase;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Net.Sockets;

namespace MSC.Modbus_Slave.Connection.ModbusRtu;

/// <summary>Modbus RTU over TCP slave: сырые RTU-кадры без MBAP.</summary>
public sealed class ModbusRtuOverTcpSlave : IConnection
{
    private readonly TcpListener _listener;
    private readonly ILogger _logger;
    private readonly ModbusRtuStreamHandler _handler;
    private CancellationTokenSource? _stopCts;
    private Task? _acceptTask;
    private TcpClient? _currentClient;
    private volatile bool _running;

    public ModbusRtuOverTcpSlave(Configuration configuration, IRegisters registers, ILoggerFactory? loggerFactory = null)
    {
        _logger = loggerFactory?.CreateLogger<ModbusRtuOverTcpSlave>() ?? NullLogger<ModbusRtuOverTcpSlave>.Instance;
        _listener = new TcpListener(configuration.IP, configuration.Port);
        _handler = new ModbusRtuStreamHandler(
            new ModbusRequestProcessor(configuration.Id, registers, loggerFactory?.CreateLogger<ModbusRequestProcessor>()),
            configuration.Timeout, loggerFactory?.CreateLogger<ModbusRtuStreamHandler>());
    }

    public void Start()
    {
        if (_running) return;
        _stopCts = new CancellationTokenSource();
        _listener.Start();
        _logger.LogDebug("RTU over TCP listener запущен на {Endpoint}.", _listener.LocalEndpoint);
        _running = true;
        _acceptTask = Task.Run(() => AcceptLoopAsync(_stopCts.Token));
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _stopCts?.Cancel();
        try { _listener.Stop(); } catch { }
        try { _currentClient?.Close(); } catch { }
        try { _acceptTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _acceptTask = null;
        _stopCts?.Dispose();
        _stopCts = null;
    }

    public void Dispose() => Stop();

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(ct); }
            catch (OperationCanceledException) { break; }
            catch (SocketException) { break; }
            catch (InvalidOperationException) { break; }

            try
            {
                _currentClient = client;
                _logger.LogDebug("Принято RTU over TCP-подключение от {Remote}.", client.Client.RemoteEndPoint);
                await _handler.HandleAsync(client.GetStream(), ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { _logger.LogWarning(ex, "Ошибка RTU over TCP-соединения."); }
            finally
            {
                _currentClient = null;
                _logger.LogDebug("RTU over TCP-подключение закрыто.");
                client.Close();
            }
        }
    }
}
