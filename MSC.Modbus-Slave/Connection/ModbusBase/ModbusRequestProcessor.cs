using Microsoft.Extensions.Logging;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;

namespace MSC.Modbus_Slave.Connection.ModbusBase;

/// <summary>
/// Общая обработка Modbus PDU (Unit ID + Function + Data) для всех транспортов.
/// </summary>
public sealed class ModbusRequestProcessor
{
    public const byte FnReadHolding = 0x03;
    public const byte FnWriteMultiple = 0x10;
    public const byte FnWriteRead = 0x17;

    private const byte ExIllegalFunction = 0x01;
    private const byte ExIllegalAddress = 0x02;
    private const byte ExIllegalValue = 0x03;

    private readonly IRegisters _registers;
    private readonly byte _devId;
    private readonly ILogger? _logger;

    public ModbusRequestProcessor(byte devId, IRegisters registers, ILogger? logger = null)
    {
        if (devId is < 1 or > 247)
            throw new ArgumentOutOfRangeException(nameof(devId), "Адрес slave'а должен быть в диапазоне 1..247.");
        _devId = devId;
        _registers = registers ?? throw new ArgumentNullException(nameof(registers));
        _logger = logger;
    }

    /// <summary>Возвращает PDU ответа либо null, если отвечать не нужно.</summary>
    public byte[]? Process(ReadOnlySpan<byte> request)
    {
        _logger?.LogTrace("Modbus PDU получен ({Length} байт): {Pdu}", request.Length, Convert.ToHexString(request));
        if (request.Length < 2)
        {
            _logger?.LogDebug("Modbus PDU отклонён: длина меньше 2 байт.");
            return null;
        }
        if (request[0] != _devId)
        {
            _logger?.LogTrace("Modbus PDU пропущен: Unit ID {UnitId} не совпадает с {ExpectedId}.", request[0], _devId);
            return null;
        }

        _logger?.LogDebug("Обработка Modbus-функции 0x{Function:X2} для Unit ID {UnitId}.", request[1], request[0]);
        byte[]? response = request[1] switch
        {
            FnReadHolding => HandleRead(request),
            FnWriteMultiple => HandleWriteMultiple(request),
            FnWriteRead => HandleWriteRead(request),
            _ => MakeException(request[1], ExIllegalFunction)
        };

        if (response is not null)
            _logger?.LogTrace("Modbus PDU ответа сформирован ({Length} байт): {Pdu}", response.Length, Convert.ToHexString(response));
        return response;
    }

    private byte[] HandleRead(ReadOnlySpan<byte> request)
    {
        if (request.Length != 6)
            return MakeException(FnReadHolding, ExIllegalValue);

        ushort start = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(2, 2));
        ushort quantity = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(4, 2));
        if (quantity == 0 || start + quantity > _registers.Count)
        {
            _logger?.LogWarning("Чтение регистров отклонено: диапазон {Start}..{End} выходит за границы (всего {Count}).",
                start, (int)start + quantity - 1, _registers.Count);
            return MakeException(FnReadHolding, ExIllegalAddress);
        }

        _logger?.LogDebug("Чтение holding-регистров: адрес {Start}, количество {Quantity}.", start, quantity);
        ushort[] registers = _registers.GetAll();
        var response = new byte[3 + quantity * 2];
        response[0] = _devId;
        response[1] = FnReadHolding;
        response[2] = (byte)(quantity * 2);
        for (int i = 0; i < quantity; i++)
            BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(3 + i * 2, 2), registers[start + i]);
        return response;
    }

    private byte[] HandleWriteMultiple(ReadOnlySpan<byte> request)
    {
        if (request.Length < 7)
            return MakeException(FnWriteMultiple, ExIllegalValue);

        ushort start = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(2, 2));
        ushort quantity = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(4, 2));
        byte byteCount = request[6];
        if (byteCount != quantity * 2 || request.Length != 7 + byteCount)
            return MakeException(FnWriteMultiple, ExIllegalValue);
        if (quantity == 0 || start + quantity > _registers.Count)
        {
            _logger?.LogWarning("Запись регистров отклонена: диапазон {Start}..{End} выходит за границы (всего {Count}).",
                start, (int)start + quantity - 1, _registers.Count);
            return MakeException(FnWriteMultiple, ExIllegalAddress);
        }

        ushort[] registers = _registers.GetAll();
        for (int i = 0; i < quantity; i++)
            registers[start + i] = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(7 + i * 2, 2));
        _registers.SetAll(registers);
        _logger?.LogDebug("Запись holding-регистров: адрес {Start}, количество {Quantity}, данные {Data}.",
            start, quantity, Convert.ToHexString(request.Slice(7, byteCount)));

        var response = new byte[6];
        response[0] = _devId;
        response[1] = FnWriteMultiple;
        request.Slice(2, 4).CopyTo(response.AsSpan(2));
        return response;
    }

    private byte[] HandleWriteRead(ReadOnlySpan<byte> request)
    {
        if (request.Length < 11)
            return MakeException(FnWriteRead, ExIllegalValue);

        ushort readStart = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(2, 2));
        ushort readQuantity = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(4, 2));
        ushort writeStart = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(6, 2));
        ushort writeQuantity = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(8, 2));
        byte byteCount = request[10];
        if (byteCount != writeQuantity * 2 || request.Length != 11 + byteCount)
            return MakeException(FnWriteRead, ExIllegalValue);
        if (readQuantity == 0 || readStart + readQuantity > _registers.Count ||
            writeQuantity == 0 || writeStart + writeQuantity > _registers.Count)
        {
            _logger?.LogWarning("Функция 0x17 отклонена: чтение {ReadStart}+{ReadCount}, запись {WriteStart}+{WriteCount}, размер блока {RegistersCount}.",
                readStart, readQuantity, writeStart, writeQuantity, _registers.Count);
            return MakeException(FnWriteRead, ExIllegalAddress);
        }

        ushort[] registers = _registers.GetAll();
        for (int i = 0; i < writeQuantity; i++)
            registers[writeStart + i] = BinaryPrimitives.ReadUInt16BigEndian(request.Slice(11 + i * 2, 2));
        _registers.SetAll(registers);
        _logger?.LogDebug("Функция 0x17: запись {WriteCount} регистров с адреса {WriteStart}, чтение {ReadCount} с адреса {ReadStart}.",
            writeQuantity, writeStart, readQuantity, readStart);

        var response = new byte[3 + readQuantity * 2];
        response[0] = _devId;
        response[1] = FnWriteRead;
        response[2] = (byte)(readQuantity * 2);
        for (int i = 0; i < readQuantity; i++)
            BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(3 + i * 2, 2), registers[readStart + i]);
        return response;
    }

    private byte[] MakeException(byte function, byte error)
    {
        _logger?.LogWarning("Modbus-функция 0x{Function:X2} завершилась исключением 0x{Error:X2}.", function, error);
        return [_devId, (byte)(0x80 | function), error];
    }
}
