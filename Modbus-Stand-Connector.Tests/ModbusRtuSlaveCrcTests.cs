using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Connection.ModbusBase;
using MSC.Modbus_Slave.Connection.ModbusIP;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class ModbusRtuSlaveCrcTests : IDisposable
{
    private const byte DevId = 1;

    private readonly RegisterBlock _registers = new(12);
    private readonly ModbusTcpSlave _slave;
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;

    public ModbusRtuSlaveCrcTests()
    {
        var config = new Configuration(IPAddress.Loopback, GetFreePort(), DevId, 200, useCrc: true, "TM12", ConnectionType.Serial, new());
        _slave = new ModbusTcpSlave(config, _registers);
        _slave.Start();

        _client = new TcpClient();
        _client.Connect(IPAddress.Loopback, config.Port);
        _stream = _client.GetStream();
        _stream.ReadTimeout = 3000;
    }

    public void Dispose()
    {
        _client.Close();
        _slave.Stop();
    }

    [Fact]
    public async Task BadCrc_Ignored_GoodCrc_Answered()
    {
        // 1. Кадр с испорченным CRC — игнор, ответа нет
        var bad = BuildRequestWithCrc(1, DevId, ModbusTcpSlave.FnReadHolding, 0, 0, 0, 1);
        bad[^1] ^= 0xFF;
        await _stream.WriteAsync(bad);
        await AssertNoResponseAsync();

        // 2. Корректный кадр — ответ приходит, и в ответе валидный CRC
        await _stream.WriteAsync(BuildRequestWithCrc(2, DevId, ModbusTcpSlave.FnReadHolding, 0, 0, 0, 1));
        var (tid, pdu, respCrc) = await ReadFrameWithCrcAsync();

        Assert.Equal((ushort)2, tid);
        Assert.Equal(ModbusTcpSlave.FnReadHolding, pdu[1]);
        Assert.Equal(ModbusCrc.Calc(pdu), respCrc); // CRC ответа посчитан по PDU
    }

    // ────────────────────────── helpers ──────────────────────────

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static byte[] BuildRequestWithCrc(ushort tid, byte unitId, byte fn, params byte[] data)
    {
        var pdu = new byte[2 + data.Length];
        pdu[0] = unitId;
        pdu[1] = fn;
        data.CopyTo(pdu, 2);

        var frame = new byte[6 + pdu.Length + 2];
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(0, 2), tid);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4, 2), (ushort)pdu.Length);
        pdu.CopyTo(frame, 6);

        ushort crc = ModbusCrc.Calc(pdu);
        frame[^2] = (byte)(crc & 0xFF); // младший байт первым
        frame[^1] = (byte)(crc >> 8);
        return frame;
    }

    private async Task<(ushort Tid, byte[] Pdu, ushort Crc)> ReadFrameWithCrcAsync()
    {
        var hdr = new byte[6];
        await ReadExactAsync(hdr);
        ushort len = BinaryPrimitives.ReadUInt16BigEndian(hdr.AsSpan(4, 2));

        var body = new byte[len + 2]; // PDU + CRC16
        await ReadExactAsync(body);

        ushort tid = BinaryPrimitives.ReadUInt16BigEndian(hdr.AsSpan(0, 2));
        ushort crc = BitConverter.ToUInt16(body, len);
        return (tid, body.AsSpan(0, len).ToArray(), crc);
    }

    private async Task ReadExactAsync(byte[] buf)
    {
        int read = 0;
        while (read < buf.Length)
        {
            int n = await _stream.ReadAsync(buf.AsMemory(read));
            if (n == 0) throw new IOException("Соединение закрыто slave'ом");
            read += n;
        }
    }

    private async Task AssertNoResponseAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await _stream.ReadAsync(new byte[64], cts.Token));
    }
}
