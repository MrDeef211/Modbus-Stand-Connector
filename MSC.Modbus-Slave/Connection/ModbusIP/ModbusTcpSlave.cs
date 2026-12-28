using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MSC.Modbus_Slave.Connection.ModbusBase;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace MSC.Modbus_Slave.Connection.ModbusIP;

/// <summary>Modbus TCP slave: MBAP поверх TCP.</summary>
public sealed class ModbusTcpSlave : IConnection
{
    public const byte FnReadHolding = ModbusRequestProcessor.FnReadHolding;
    public const byte FnWriteMultiple = ModbusRequestProcessor.FnWriteMultiple;
    public const byte FnWriteRead = ModbusRequestProcessor.FnWriteRead;

    private const int MbapHeaderSize = 6;
    private const int MaxPduSize = 254;
    private readonly TcpListener _listener;
    private readonly ILogger _logger;
    private readonly ModbusRequestProcessor _processor;
    private readonly bool _useCrc;
    private readonly int _timeout;
    private CancellationTokenSource? _stopCts;
    private Task? _acceptTask;
    private volatile bool _running;
    private TcpClient? _currentClient;

    public ModbusTcpSlave(Configuration configuration, IRegisters registers, ILoggerFactory? loggerFactory = null)
        : this(configuration.IP, configuration, registers, loggerFactory) { }

    public ModbusTcpSlave(IPAddress ip, Configuration configuration, IRegisters registers, ILoggerFactory? loggerFactory = null)
    {
        _logger = loggerFactory?.CreateLogger<ModbusTcpSlave>() ?? NullLogger<ModbusTcpSlave>.Instance;
        _processor = new ModbusRequestProcessor(configuration.Id, registers,
            loggerFactory?.CreateLogger<ModbusRequestProcessor>());
        _useCrc = configuration.UseCRC;
        _timeout = configuration.Timeout;
        _listener = new TcpListener(ip, configuration.Port);
    }

    public void Start()
    {
        if (_running) return;
        _stopCts = new CancellationTokenSource();
        _listener.Start();
        _logger.LogDebug("Modbus TCP listener запущен на {Endpoint}.", _listener.LocalEndpoint);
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
                _logger.LogDebug("Принято TCP-подключение Modbus-мастера от {Remote}.", client.Client.RemoteEndPoint);
                await HandleConnectionAsync(client, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { _logger.LogWarning(ex, "Ошибка TCP-соединения Modbus slave."); }
            finally
            {
                _currentClient = null;
                _logger.LogDebug("TCP-подключение Modbus-мастера закрыто.");
                client.Close();
            }
        }
    }

    private async Task HandleConnectionAsync(TcpClient client, CancellationToken ct)
    {
        using NetworkStream stream = client.GetStream();
        var header = new byte[MbapHeaderSize];
        while (!ct.IsCancellationRequested)
        {
            if (!await ModbusStreamReader.ReadExactAsync(stream, header, ct)) return;

            ushort transactionId = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(0, 2));
            ushort protocolId = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2, 2));
            ushort declaredLength = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4, 2));
            if (protocolId != 0)
            {
                _logger.LogWarning("Получен Modbus TCP-кадр с неподдерживаемым Protocol ID {ProtocolId}.", protocolId);
                return;
            }

            using var ioCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (_timeout > 0) ioCts.CancelAfter(_timeout);
            byte[]? request = await ReadPduAsync(stream, declaredLength, ioCts.Token);
            if (request is null) return;

            if (_useCrc)
            {
                var crcBuffer = new byte[2];
                if (!await ModbusStreamReader.ReadExactAsync(stream, crcBuffer, ioCts.Token)) return;
                if (ModbusCrc.Calc(request) != BinaryPrimitives.ReadUInt16LittleEndian(crcBuffer))
                {
                    _logger.LogDebug("Modbus TCP-кадр отклонён: неверный дополнительный CRC.");
                    continue;
                }
            }

            _logger.LogTrace("Получен Modbus TCP PDU, TransactionId={TransactionId}: {Pdu}", transactionId, Convert.ToHexString(request));
            byte[]? response = _processor.Process(request);
            if (response is null)
            {
                _logger.LogTrace("Ответ Modbus TCP не требуется (TransactionId={TransactionId}).", transactionId);
                continue;
            }
            byte[] frame = MakeFrame(transactionId, response, _useCrc);
            try
            {
                await stream.WriteAsync(frame, ioCts.Token);
                _logger.LogTrace("Отправлен Modbus TCP ответ, TransactionId={TransactionId}: {Frame}", transactionId, Convert.ToHexString(frame));
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning("Таймаут отправки Modbus TCP-ответа (TransactionId={TransactionId}).", transactionId);
            }
            catch (IOException ex)
            {
                _logger.LogDebug(ex, "Ошибка записи в TCP-поток Modbus.");
                return;
            }
            catch (ObjectDisposedException) { return; }
        }
    }

    private static async ValueTask<byte[]?> ReadPduAsync(Stream stream, ushort declaredLength, CancellationToken ct)
    {
        var head = new byte[2];
        if (!await ModbusStreamReader.ReadExactAsync(stream, head, ct)) return null;

        int fixedPart;
        int byteCountIndex;
        switch (head[1])
        {
            case FnReadHolding: fixedPart = 4; byteCountIndex = -1; break;
            case FnWriteMultiple: fixedPart = 5; byteCountIndex = 6; break;
            case FnWriteRead: fixedPart = 9; byteCountIndex = 10; break;
            default:
                if (declaredLength < 2 || declaredLength > MaxPduSize) return null;
                fixedPart = declaredLength - 2;
                byteCountIndex = -1;
                break;
        }

        var pdu = new byte[2 + fixedPart];
        pdu[0] = head[0];
        pdu[1] = head[1];
        if (!await ModbusStreamReader.ReadExactAsync(stream, pdu, 2, fixedPart, ct)) return null;
        if (byteCountIndex >= 0)
        {
            int dataLength = pdu[byteCountIndex];
            if (2 + fixedPart + dataLength > MaxPduSize) return null;
            Array.Resize(ref pdu, 2 + fixedPart + dataLength);
            if (!await ModbusStreamReader.ReadExactAsync(stream, pdu, 2 + fixedPart, dataLength, ct)) return null;
        }
        return pdu;
    }

    internal static byte[] MakeFrame(ushort transactionId, ReadOnlySpan<byte> pdu, bool useCrc)
    {
        var frame = new byte[MbapHeaderSize + pdu.Length + (useCrc ? 2 : 0)];
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(0, 2), transactionId);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4, 2), (ushort)pdu.Length);
        pdu.CopyTo(frame.AsSpan(MbapHeaderSize));
        if (useCrc)
        {
            ushort crc = ModbusCrc.Calc(pdu);
            BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(frame.Length - 2, 2), crc);
        }
        return frame;
    }
}
