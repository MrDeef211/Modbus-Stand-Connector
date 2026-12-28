namespace MSC.Modbus_Slave.Connection.ModbusBase;

internal static class ModbusStreamReader
{
    public static ValueTask<bool> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken ct) =>
        ReadExactAsync(stream, buffer, 0, buffer.Length, ct);

    public static async ValueTask<bool> ReadExactAsync(Stream stream, byte[] buffer, int offset, int count, CancellationToken ct)
    {
        int read = 0;
        while (read < count)
        {
            int received;
            try { received = await stream.ReadAsync(buffer.AsMemory(offset + read, count - read), ct); }
            catch (IOException) { return false; }
            catch (ObjectDisposedException) { return false; }
            catch (OperationCanceledException) { return false; }
            if (received == 0) return false;
            read += received;
        }
        return true;
    }
}
