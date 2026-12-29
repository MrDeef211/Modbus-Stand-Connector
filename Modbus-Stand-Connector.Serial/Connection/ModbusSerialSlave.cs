using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Connection.ModbusBase;
using MSC.Modbus_Slave.Connection.ModbusRtu;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.IO.Ports;

namespace MSC.Modbus_Slave.Connection.ModbusRtu;

/// <summary>Modbus RTU slave через последовательный порт.</summary>
public sealed class ModbusSerialSlave : IConnection
{
    private readonly SerialConfiguration _configuration;
    private readonly ILogger _logger;
    private readonly ModbusRtuStreamHandler _handler;
    private readonly Lock _sync = new();
    private SerialPort? _port;
    private CancellationTokenSource? _stopCts;
    private Task? _receiveTask;
    private volatile bool _running;

    public ModbusSerialSlave(SerialConfiguration configuration, IRegisters registers, ILoggerFactory? loggerFactory = null)
    {
        _configuration = configuration;
        _logger = loggerFactory?.CreateLogger<ModbusSerialSlave>() ?? NullLogger<ModbusSerialSlave>.Instance;
        _handler = new ModbusRtuStreamHandler(
            new ModbusRequestProcessor(configuration.Id, registers, loggerFactory?.CreateLogger<ModbusRequestProcessor>()),
            configuration.Timeout, loggerFactory?.CreateLogger<ModbusRtuStreamHandler>());
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_running) return;
            _port = new SerialPort(
                _configuration.ModbusPortName,
                _configuration.ModbusBaudRate,
                _configuration.ModbusParity,
                _configuration.ModbusDataBits,
                _configuration.ModbusStopBits)
            {
                Handshake = _configuration.ModbusHandshake,
                ReadTimeout = _configuration.Timeout > 0 ? _configuration.Timeout : 500,
                WriteTimeout = _configuration.Timeout > 0 ? _configuration.Timeout : 500
            };
            _port.Open();
            _logger.LogDebug("Serial Modbus slave открыл порт {PortName}.", _configuration.ModbusPortName);
            _stopCts = new CancellationTokenSource();
            _running = true;
            _receiveTask = Task.Run(() => ReceiveLoopAsync(_stopCts.Token));
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (!_running) return;
            _running = false;
            _stopCts?.Cancel();
            try { _port?.Close(); } catch { }
            try { _receiveTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
            _receiveTask = null;
            _port?.Dispose();
            _port = null;
            _stopCts?.Dispose();
            _stopCts = null;
        }
    }

    public void Dispose() => Stop();

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        try { await _handler.HandleAsync(_port!.BaseStream, ct); }
        catch (Exception ex) when (!ct.IsCancellationRequested) { _logger.LogWarning(ex, "Ошибка цикла Serial Modbus slave."); }
    }
}
