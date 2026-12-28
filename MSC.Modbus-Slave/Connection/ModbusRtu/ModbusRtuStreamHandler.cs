using Microsoft.Extensions.Logging;
using MSC.Modbus_Slave.Connection.ModbusBase;

namespace MSC.Modbus_Slave.Connection.ModbusRtu;

/// <summary>Чтение RTU-кадров из потока TCP или последовательного порта.</summary>
internal sealed class ModbusRtuStreamHandler(ModbusRequestProcessor processor, int timeout, ILogger? logger = null)
{
    public async Task HandleAsync(Stream stream, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var head = new byte[2];
            if (!await ModbusStreamReader.ReadExactAsync(stream, head, ct)) return;

            using var ioCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (timeout > 0) ioCts.CancelAfter(timeout);
            byte[]? request = await ReadFrameAsync(stream, head, ioCts.Token);
            if (request is null) return;
            logger?.LogTrace("Получен RTU-кадр ({Length} байт): {Frame}", request.Length, Convert.ToHexString(request));
            if (!ModbusRtuFrame.HasValidCrc(request))
            {
                logger?.LogDebug("RTU-кадр отклонён: неверный CRC ({Frame}).", Convert.ToHexString(request));
                continue;
            }

            byte[]? response = processor.Process(request.AsSpan(0, request.Length - 2));
            if (response is null)
            {
                logger?.LogTrace("Ответ RTU не требуется: кадр предназначен другому Unit ID.");
                continue;
            }
            byte[] responseFrame = ModbusRtuFrame.AddCrc(response);
            try
            {
                await stream.WriteAsync(responseFrame, ioCts.Token);
                logger?.LogTrace("Отправлен RTU-кадр ({Length} байт): {Frame}", responseFrame.Length, Convert.ToHexString(responseFrame));
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                logger?.LogWarning("Таймаут отправки RTU-ответа.");
            }
            catch (IOException ex)
            {
                logger?.LogDebug(ex, "Ошибка записи RTU-ответа в поток.");
                return;
            }
            catch (ObjectDisposedException) { return; }
        }
    }

    private static async ValueTask<byte[]?> ReadFrameAsync(Stream stream, byte[] head, CancellationToken ct)
    {
        int fixedPart;
        int byteCountIndex;
        switch (head[1])
        {
            case ModbusRequestProcessor.FnReadHolding: fixedPart = 4; byteCountIndex = -1; break;
            case ModbusRequestProcessor.FnWriteMultiple: fixedPart = 5; byteCountIndex = 6; break;
            case ModbusRequestProcessor.FnWriteRead: fixedPart = 9; byteCountIndex = 10; break;
            default: fixedPart = 0; byteCountIndex = -1; break;
        }

        var frame = new byte[2 + fixedPart + 2];
        head.CopyTo(frame, 0);
        if (!await ModbusStreamReader.ReadExactAsync(stream, frame, 2, fixedPart, ct)) return null;
        if (byteCountIndex >= 0)
        {
            int dataLength = frame[byteCountIndex];
            if (2 + fixedPart + dataLength + 2 > 256) return null;
            Array.Resize(ref frame, 2 + fixedPart + dataLength + 2);
            if (!await ModbusStreamReader.ReadExactAsync(stream, frame, 2 + fixedPart, dataLength + 2, ct)) return null;
        }
        else if (!await ModbusStreamReader.ReadExactAsync(stream, frame, frame.Length - 2, 2, ct)) return null;
        return frame;
    }
}
