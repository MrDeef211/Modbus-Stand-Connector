using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MSC.Modbus_Slave.Connection.ModbusBase;
using MSC.Modbus_Slave.Connection.ModbusRtu;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;
using System.Net.Sockets;

namespace MSC.Modbus_Slave.Connection.ModbusIP;

/// <summary>Modbus UDP slave: MBAP поверх UDP.</summary>
public sealed class ModbusUdpSlave(Configuration configuration, IRegisters registers, ILoggerFactory? loggerFactory = null)
    : ModbusUdpSlaveBase(configuration, registers, useMbap: true, loggerFactory)
{
}

/// <summary>Modbus RTU over UDP slave: сырые RTU-кадры без MBAP.</summary>
public sealed class ModbusRtuOverUdpSlave(Configuration configuration, IRegisters registers, ILoggerFactory? loggerFactory = null)
    : ModbusUdpSlaveBase(configuration, registers, useMbap: false, loggerFactory)
{
}

public abstract class ModbusUdpSlaveBase : IConnection
{
    private readonly Configuration _configuration;
    private readonly ILogger _logger;
    private readonly ModbusRequestProcessor _processor;
    private readonly bool _useMbap;
    private readonly bool _useCrc;
    private UdpClient? _udp;
    private CancellationTokenSource? _stopCts;
    private Task? _receiveTask;
    private volatile bool _running;

    protected ModbusUdpSlaveBase(Configuration configuration, IRegisters registers, bool useMbap, ILoggerFactory? loggerFactory = null)
    {
        _configuration = configuration;
        _logger = loggerFactory?.CreateLogger<ModbusUdpSlaveBase>() ?? NullLogger<ModbusUdpSlaveBase>.Instance;
        _processor = new ModbusRequestProcessor(configuration.Id, registers, loggerFactory?.CreateLogger<ModbusRequestProcessor>());
        _useMbap = useMbap;
        _useCrc = useMbap ? configuration.UseCRC : true;
    }

    public void Start()
    {
        if (_running) return;
        _udp = new UdpClient(new System.Net.IPEndPoint(_configuration.IP, _configuration.Port));
        _logger.LogDebug("Modbus UDP slave слушает {Endpoint}.", _udp.Client.LocalEndPoint);
        _stopCts = new CancellationTokenSource();
        _running = true;
        _receiveTask = Task.Run(() => ReceiveLoopAsync(_stopCts.Token));
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _stopCts?.Cancel();
        try { _udp?.Close(); } catch { }
        try { _receiveTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _receiveTask = null;
        _udp?.Dispose();
        _udp = null;
        _stopCts?.Dispose();
        _stopCts = null;
    }

    public void Dispose() => Stop();

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            UdpReceiveResult datagram;
            try { datagram = await _udp!.ReceiveAsync(ct); }
            catch (OperationCanceledException) { break; }
            catch (SocketException) when (ct.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { continue; }

            try { await ProcessDatagramAsync(datagram, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (SocketException ex) when (!ct.IsCancellationRequested) { _logger.LogDebug(ex, "Ошибка сетевой операции Modbus UDP."); }
        }
    }

    private async Task ProcessDatagramAsync(UdpReceiveResult datagram, CancellationToken ct)
    {
        ReadOnlySpan<byte> frame = datagram.Buffer;
        _logger.LogTrace("Получена UDP-дейтаграмма от {Remote} ({Length} байт): {Data}", datagram.RemoteEndPoint, frame.Length, Convert.ToHexString(frame));
        ushort transactionId = 0;
        int payloadOffset = 0;

        if (_useMbap)
        {
            if (frame.Length < 8 || BinaryPrimitives.ReadUInt16BigEndian(frame.Slice(2, 2)) != 0) return;
            transactionId = BinaryPrimitives.ReadUInt16BigEndian(frame);
            payloadOffset = 6;
        }

        int crcSize = _useCrc ? 2 : 0;
        if (frame.Length < payloadOffset + 2 + crcSize) return;
        ReadOnlySpan<byte> request = frame.Slice(payloadOffset, frame.Length - payloadOffset - crcSize);
        if (_useCrc)
        {
            ushort receivedCrc = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(frame.Length - 2, 2));
            if (ModbusCrc.Calc(request) != receivedCrc)
            {
                _logger.LogDebug("UDP-кадр от {Remote} отклонён: неверный CRC.", datagram.RemoteEndPoint);
                return;
            }
        }

        byte[]? response = _processor.Process(request);
        if (response is null) return;

        byte[] responseFrame = _useMbap
            ? ModbusTcpSlave.MakeFrame(transactionId, response, _useCrc)
            : ModbusRtuFrame.AddCrc(response);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (_configuration.Timeout > 0) timeoutCts.CancelAfter(_configuration.Timeout);
        await _udp!.SendAsync(responseFrame, datagram.RemoteEndPoint, timeoutCts.Token);
        _logger.LogTrace("Отправлен UDP-ответ для {Remote} ({Length} байт): {Data}", datagram.RemoteEndPoint, responseFrame.Length, Convert.ToHexString(responseFrame));
    }
}
