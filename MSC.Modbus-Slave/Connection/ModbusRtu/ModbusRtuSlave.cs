using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace MSC.Modbus_Slave.Connection.ModbusRtu;

/// <summary>
/// ВАЖНО: поле Length у master'а из SsCore не всегда корректно (напр., в 0x10
/// там константа 3), поэтому размер PDU вычислятся по коду функции, а Length
/// используем только для неизвестных функций.
/// </summary>
public sealed class ModbusRtuSlave : IConnection
{
    public const byte FnReadHolding = 0x03;
    public const byte FnWriteMultiple = 0x10;
    public const byte FnWriteRead = 0x17;

    private const byte ExIllegalFunction = 0x01;
    private const byte ExIllegalAddress = 0x02;
    private const byte ExIllegalValue = 0x03;

    private const int MbapHdrSize = 6;
    private const int MaxPduSize = 254;
    private const int CrcSize = 2;

    private readonly TcpListener _listener;
    private readonly IRegisters _registers;
    private readonly byte _devId;
    private readonly bool _useCrc;
    private readonly int _timeout;
    private Thread? _thread;
    private volatile bool _running;
    private TcpClient? _currentClient;

    /// <summary>
    /// Slave на localhost.
    /// </summary>
    public ModbusRtuSlave(Configuration configuration, IRegisters registers)
        : this(IPAddress.Loopback, configuration, registers)
    {
    }

    public ModbusRtuSlave(IPAddress ip, Configuration configuration, IRegisters registers)
    {
        if (configuration.Id == 0 || configuration.Id > 247)
            throw new ArgumentOutOfRangeException(nameof(configuration.Id), "Адрес slave'а должен быть в диапазоне 1..247.");
        _devId = configuration.Id;
        _registers = registers ?? throw new ArgumentNullException(nameof(registers));
        _useCrc = configuration.UseCRC;
        _timeout = configuration.Timeout;
        _listener = new TcpListener(ip, configuration.Port);
    }

    public void Start()
    {
        if (_running)
            return;
        _listener.Start();
        _running = true;
        _thread = new Thread(AcceptLoop) { IsBackground = true, Name = "ModbusTcpSlave" };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        try
        {
            _listener.Stop();
            _currentClient?.Close();
        }
        catch
        {

        }
        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
    }

    public void Dispose() => Stop();

    // ────────────────────────── приём подключений ──────────────────────────

    private void AcceptLoop()
    {
        while (_running)
        {
            TcpClient client;
            try
            {
                client = _listener.AcceptTcpClient();
            }
            catch (SocketException)
            {
                break; 
            }
            catch (InvalidOperationException)
            {
                break;
            }

            try
            {
                _currentClient = client;
                HandleConnection(client);
            }
            catch (Exception)
            {
            }
            finally
            {
                _currentClient = null;
                client.Close();
            }
        }
    }

    private void HandleConnection(TcpClient client)
    {
        using NetworkStream stream = client.GetStream();
        var hdr = new byte[MbapHdrSize];

        while (_running)
        {
            if (!ReadExact(stream, hdr, 0, MbapHdrSize)) return;

            ushort transactId = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(0, 2));
            ushort protId = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(2, 2));
            ushort length = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(4, 2));

            if (protId != 0)
                return;

            var head = new byte[2];
            if (!ReadExact(stream, head, 0, 2)) return;


            if (!ReadPdu(stream, head[0], head[1], length, out byte[] pdu))
                return;

            if (_useCrc)
            {
                var crcBuf = new byte[CrcSize];
                if (!ReadExact(stream, crcBuf, 0, CrcSize)) return;
                if (ModbusCrc.Calc(pdu) != BitConverter.ToUInt16(crcBuf, 0))
                    continue;
            }

            byte[]? response = ProcessRequest(transactId, pdu);
            if (response != null)
                stream.Write(response, 0, response.Length);
        }
    }

    /// <summary>
    /// Читает остаток PDU после UnitId+Fn. Для известных функций размер известен
    /// заранее (для 0x10/0x17 — после чтения byteCount); для прочих берём Length.
    /// </summary>
    private static bool ReadPdu(NetworkStream stream, byte unitId, byte fn, ushort length, out byte[] pdu)
    {
        pdu = Array.Empty<byte>();

        int fixedPart;
        int byteCountPos;
        switch (fn)
        {
            case FnReadHolding:
                fixedPart = 4; byteCountPos = -1; break;
            case FnWriteMultiple:
                fixedPart = 5; byteCountPos = 6; break;
            case FnWriteRead:
                fixedPart = 9; byteCountPos = 10; break;
            default:
                if (length < 2 || length > MaxPduSize) return false;
                fixedPart = length - 2; byteCountPos = -1; break;
        }

        pdu = new byte[2 + fixedPart];
        pdu[0] = unitId;
        pdu[1] = fn;
        if (!ReadExact(stream, pdu, 2, fixedPart))
        {
            pdu = Array.Empty<byte>();
            return false;
        }

        if (byteCountPos >= 0)
        {
            int dataLen = pdu[byteCountPos];
            if (2 + fixedPart + dataLen > MaxPduSize) return false; // мусор
            Array.Resize(ref pdu, 2 + fixedPart + dataLen);
            if (!ReadExact(stream, pdu, 2 + fixedPart, dataLen))
            {
                pdu = Array.Empty<byte>();
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Читает ровно count байт, начиная с offset; false — разрыв/ошибка соединения.
    /// </summary>
    private static bool ReadExact(NetworkStream stream, byte[] buf, int offset, int count)
    {
        int read = 0;
        while (read < count)
        {
            int n = stream.Read(buf, offset + read, count - read);
            if (n == 0)
                return false;
            read += n;
        }
        return true;
    }

    // ────────────────────────── обработка запросов ──────────────────────────

    /// <summary>
    /// Возвращает полный MBAP-кадр ответа или null (не отвечаем).
    /// </summary>
    private byte[]? ProcessRequest(ushort transactId, ReadOnlySpan<byte> pdu)
    {
        if (pdu.Length < 2) return null;
        if (pdu[0] != _devId) return null;

        byte fn = pdu[1];
        return fn switch
        {
            FnReadHolding => HandleRead(transactId, pdu),
            FnWriteMultiple => HandleWriteMultiple(transactId, pdu),
            FnWriteRead => HandleWriteRead(transactId, pdu),
            _ => MakeException(transactId, fn, ExIllegalFunction),
        };
    }

    private byte[] HandleRead(ushort transactId, ReadOnlySpan<byte> req)
    {
        if (req.Length != 6)
            return MakeException(transactId, FnReadHolding, ExIllegalValue);

        ushort start = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(2, 2));
        ushort qty = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(4, 2));

        if (qty == 0 || start + qty > _registers.Count)
            return MakeException(transactId, FnReadHolding, ExIllegalAddress);

        ushort[] all = _registers.GetAll();

        var body = new byte[3 + qty * 2];
        body[0] = _devId;
        body[1] = FnReadHolding;
        body[2] = (byte)(qty * 2);
        for (int i = 0; i < qty; i++)
            BinaryPrimitives.WriteUInt16BigEndian(body.AsSpan(3 + i * 2, 2), all[start + i]);
        return MakeFrame(transactId, body);
    }

    private byte[] HandleWriteMultiple(ushort transactId, ReadOnlySpan<byte> req)
    {
        if (req.Length < 7)
            return MakeException(transactId, FnWriteMultiple, ExIllegalValue);

        ushort start = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(2, 2));
        ushort qty = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(4, 2));
        byte byteCount = req[6];

        if (byteCount != qty * 2 || req.Length != 7 + byteCount)
            return MakeException(transactId, FnWriteMultiple, ExIllegalValue);
        if (qty == 0 || start + qty > _registers.Count)
            return MakeException(transactId, FnWriteMultiple, ExIllegalAddress);


        ushort[] all = _registers.GetAll();
        for (int i = 0; i < qty; i++)
            all[start + i] = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(7 + i * 2, 2));
        _registers.SetAll(all);

        var body = new byte[6];
        body[0] = _devId;
        body[1] = FnWriteMultiple;
        req.Slice(2, 4).CopyTo(body);
        return MakeFrame(transactId, body);
    }

    private byte[] HandleWriteRead(ushort transactId, ReadOnlySpan<byte> req)
    {
        if (req.Length < 11)
            return MakeException(transactId, FnWriteRead, ExIllegalValue);

        ushort rdStart = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(2, 2));
        ushort rdQty = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(4, 2));
        ushort wrStart = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(6, 2));
        ushort wrQty = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(8, 2));
        byte wrByteCount = req[10];

        if (wrByteCount != wrQty * 2 || req.Length != 11 + wrByteCount)
            return MakeException(transactId, FnWriteRead, ExIllegalValue);
        if (rdQty == 0 || rdStart + rdQty > _registers.Count ||
            wrQty == 0 || wrStart + wrQty > _registers.Count)
            return MakeException(transactId, FnWriteRead, ExIllegalAddress);

        ushort[] all = _registers.GetAll();
        for (int i = 0; i < wrQty; i++)
            all[wrStart + i] = BinaryPrimitives.ReadUInt16BigEndian(req.Slice(11 + i * 2, 2));
        _registers.SetAll(all);

        var body = new byte[3 + rdQty * 2];
        body[0] = _devId;
        body[1] = FnWriteRead;
        body[2] = (byte)(rdQty * 2);
        for (int i = 0; i < rdQty; i++)
            BinaryPrimitives.WriteUInt16BigEndian(body.AsSpan(3 + i * 2, 2), all[rdStart + i]);
        return MakeFrame(transactId, body);
    }

    // ────────────────────────── сервис ──────────────────────────
    private byte[] MakeException(ushort transactId, byte fn, byte errCode)
    {
        var body = new byte[3];
        body[0] = _devId;
        body[1] = (byte)(0x80 | fn);
        body[2] = errCode;
        return MakeFrame(transactId, body);
    }

    /// <summary>
    /// Обертывает PDU в MBAP-заголовок
    /// и при включённом флаге дописывает CRC16 в конец кадра.
    /// </summary>
    private byte[] MakeFrame(ushort transactId, ReadOnlySpan<byte> body)
    {
        var frame = new byte[6 + body.Length + (_useCrc ? CrcSize : 0)];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(0, 2), transactId);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4, 2), (ushort)body.Length);
        body.CopyTo(frame.AsSpan(6));

        if (_useCrc)
        {
            ushort crc = ModbusCrc.Calc(body);
            frame[^2] = (byte)(crc & 0xFF);
            frame[^1] = (byte)(crc >> 8);
        }
        return frame;
    }
}
