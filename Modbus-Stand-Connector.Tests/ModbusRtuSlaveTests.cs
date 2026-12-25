using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Connection.ModbusRtu;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

/// <summary>
/// Один slave на весь класс (12 регистров, localhost).
/// Каждый тест открывает своё подключение; регистры сбрасываются в нули.
/// Все чтения ограничены таймаутом — зависание теста превращается в понятный фейл.
/// </summary>
public class ModbusRtuSlaveTests : IDisposable
{
    private const byte DevId = 1;
    private static readonly TimeSpan IoTimeout = TimeSpan.FromSeconds(5);

    private static readonly RegisterBlock SharedRegisters = new(12);
    private static readonly int SharedPort = GetFreePort();
    private static readonly ModbusTcpSlave SharedSlave = CreateSlave(SharedPort);

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;

    public ModbusRtuSlaveTests()
    {
        SharedRegisters.SetAll(new ushort[12]); // чистые регистры на каждый тест
        _client = new TcpClient();
        _client.Connect(IPAddress.Loopback, SharedPort);
        _stream = _client.GetStream();
    }

    private static ModbusTcpSlave CreateSlave(int port)
    {
        var config = new Configuration(IPAddress.Loopback, port, DevId, 200, useCrc: false, "TM12", ConnectionType.Serial, new());
        var slave = new ModbusTcpSlave(config, SharedRegisters);
        slave.Start();
        return slave;
    }

    public void Dispose() => _client.Close();

    // ────────────────────────── 0x03 ──────────────────────────

    [Fact]
    public async Task ReadHolding_ReturnsRegisterValues()
    {
        SharedRegisters.SetAll([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120]);

        await SendAsync(BuildRequest(1, DevId, ModbusTcpSlave.FnReadHolding, 0, 0, 0, 4));
        var (tid, pdu) = ParseFrame(await ReadFrameAsync());

        Assert.Equal((ushort)1, tid);
        Assert.Equal(DevId, pdu[0]);
        Assert.Equal(ModbusTcpSlave.FnReadHolding, pdu[1]);
        Assert.Equal(8, pdu[2]); // byte count
        Assert.Equal(new ushort[] { 10, 20, 30, 40 }, ReadRegs(pdu.AsSpan(3)));
    }

    [Fact]
    public async Task ReadHolding_OutOfRange_ReturnsException02()
    {
        await SendAsync(BuildRequest(2, DevId, ModbusTcpSlave.FnReadHolding, 0, 10, 0, 5)); // 10+5 > 12
        var (_, pdu) = ParseFrame(await ReadFrameAsync());

        Assert.Equal((byte)(0x80 | ModbusTcpSlave.FnReadHolding), pdu[1]);
        Assert.Equal(0x02, pdu[2]); // illegal address
    }

    // ────────────────────────── 0x10 ──────────────────────────

    [Fact]
    public async Task WriteMultiple_WritesRegisters_AndEchoesRange()
    {
        var req = BuildRequest(3, DevId, ModbusTcpSlave.FnWriteMultiple,
            0, 2,             // start = 2
            0, 2,             // qty = 2
            4,                // byte count
            0x03, 0x09,       // 777
            0x03, 0x78);      // 888

        await SendAsync(req);
        var (tid, pdu) = ParseFrame(await ReadFrameAsync());

        Assert.Equal((ushort)3, tid);
        Assert.Equal(new byte[] { DevId, ModbusTcpSlave.FnWriteMultiple, 0, 2, 0, 2 }, pdu);
        Assert.Equal(777, SharedRegisters[2]);
        Assert.Equal(888, SharedRegisters[3]);
    }

    [Fact]
    public async Task WriteMultiple_ByteCountMismatchQty_ReturnsException03()
    {
        // byteCount=6 при qty=2, но кадр ПОЛНЫЙ (6 байт данных досылаем) —
        // иначе slave по дизайну ждал бы недостающие байты (Length не доверяем).
        var req = BuildRequest(4, DevId, ModbusTcpSlave.FnWriteMultiple,
            0, 0,             // start = 0
            0, 2,             // qty = 2  -> ожидается byteCount = 4
            6,                // byteCount = 6 (!)
            0, 1, 0, 2, 0, 3);

        await SendAsync(req);
        var (_, pdu) = ParseFrame(await ReadFrameAsync());

        Assert.Equal((byte)(0x80 | ModbusTcpSlave.FnWriteMultiple), pdu[1]);
        Assert.Equal(0x03, pdu[2]); // illegal value
    }

    // ────────────────────────── 0x17 ──────────────────────────

    [Fact]
    public async Task WriteRead_WritesAndReadsBack()
    {
        SharedRegisters.SetAll([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120]);

        var req = BuildRequest(5, DevId, ModbusTcpSlave.FnWriteRead,
            0, 0, 0, 2,   // read start 0, qty 2
            0, 4, 0, 2,   // write start 4, qty 2
            4,
            0x04, 0x57,   // 1111
            0x08, 0xAE);  // 2222

        await SendAsync(req);
        var (tid, pdu) = ParseFrame(await ReadFrameAsync());

        Assert.Equal((ushort)5, tid);
        Assert.Equal(ModbusTcpSlave.FnWriteRead, pdu[1]);
        Assert.Equal(1111, SharedRegisters[4]);
        Assert.Equal(2222, SharedRegisters[5]);
        Assert.Equal(new ushort[] { 10, 20 }, ReadRegs(pdu.AsSpan(3))); // старые значения рег. 0..1
    }

    // ────────────────────────── исключения и адресация ──────────────────────────

    [Fact]
    public async Task IllegalFunction_ReturnsException01()
    {
        await SendAsync(BuildRequest(6, DevId, 0x04, 0, 0, 0, 1));
        var (_, pdu) = ParseFrame(await ReadFrameAsync());

        Assert.Equal((byte)(0x80 | 0x04), pdu[1]);
        Assert.Equal(0x01, pdu[2]); // illegal function
    }

    [Fact]
    public async Task WrongUnitId_NoResponse_AndStreamStaysInSync()
    {
        await SendAsync(BuildRequest(7, 99, ModbusTcpSlave.FnReadHolding, 0, 0, 0, 1));
        await AssertNoResponseAsync();

        // следующий корректный запрос должен быть обработан — рассинхрона нет
        await SendAsync(BuildRequest(8, DevId, ModbusTcpSlave.FnReadHolding, 0, 0, 0, 1));
        var (tid, _) = ParseFrame(await ReadFrameAsync());
        Assert.Equal((ushort)8, tid);
    }

    [Fact]
    public async Task MasterQuirk_WrongMbapLength_StillParsesByFunctionCode()
    {
        // мастер из SsCore пишет Length=3 при PDU большего размера — slave должен
        // вычислять размер строго по коду функции
        var pdu = new byte[] { DevId, ModbusTcpSlave.FnWriteMultiple, 0, 2, 0, 2, 4, 0x03, 0x09, 0x03, 0x78 };
        var frame = new byte[6 + pdu.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(0, 2), 9);   // tid
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2, 2), 0);   // proto
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4, 2), 3);     // <-- битый Length = 3
        pdu.CopyTo(frame, 6);

        await SendAsync(frame);
        var (tid, resp) = ParseFrame(await ReadFrameAsync());

        Assert.Equal((ushort)9, tid);
        Assert.Equal(new byte[] { DevId, ModbusTcpSlave.FnWriteMultiple, 0, 2, 0, 2 }, resp);
        Assert.Equal(777, SharedRegisters[2]);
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

    private static byte[] BuildRequest(ushort tid, byte unitId, byte fn, params byte[] data)
    {
        var pdu = new byte[2 + data.Length];
        pdu[0] = unitId;
        pdu[1] = fn;
        data.CopyTo(pdu, 2);

        var frame = new byte[6 + pdu.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(0, 2), tid);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4, 2), (ushort)pdu.Length);
        pdu.CopyTo(frame, 6);
        return frame;
    }

    private async Task SendAsync(byte[] frame)
    {
        using var cts = new CancellationTokenSource(IoTimeout);
        await _stream.WriteAsync(frame, cts.Token);
    }

    private async Task<byte[]> ReadFrameAsync()
    {
        var hdr = new byte[6];
        await ReadExactAsync(hdr);
        ushort len = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(4, 2));
        var body = new byte[len];
        await ReadExactAsync(body);
        return [.. hdr, .. body];
    }

    private async Task ReadExactAsync(byte[] buf)
    {
        using var cts = new CancellationTokenSource(IoTimeout);
        int read = 0;
        while (read < buf.Length)
        {
            int n = await _stream.ReadAsync(buf.AsMemory(read), cts.Token);
            if (n == 0) throw new IOException("Соединение закрыто slave'ом");
            read += n;
        }
    }

    private static (ushort Tid, byte[] Pdu) ParseFrame(byte[] frame)
    {
        ushort tid = BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(0, 2));
        ushort len = BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(4, 2));
        return (tid, frame.AsSpan(6, len).ToArray());
    }

    private static ushort[] ReadRegs(ReadOnlySpan<byte> data)
    {
        var regs = new ushort[data.Length / 2];
        for (int i = 0; i < regs.Length; i++)
            regs[i] = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(i * 2, 2));
        return regs;
    }

    /// <summary>Утверждает, что в течение 2 с из потока не пришло ни одного байта.</summary>
    private async Task AssertNoResponseAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await _stream.ReadAsync(new byte[64], cts.Token));
    }
}
