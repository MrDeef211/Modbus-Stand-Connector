using MSC.Modbus_Slave.Connection.ModbusBase;
using System.Buffers.Binary;

namespace MSC.Modbus_Slave.Connection.ModbusRtu;

internal static class ModbusRtuFrame
{
    public static byte[] AddCrc(ReadOnlySpan<byte> pdu)
    {
        var frame = new byte[pdu.Length + 2];
        pdu.CopyTo(frame);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(pdu.Length, 2), ModbusCrc.Calc(pdu));
        return frame;
    }

    public static bool HasValidCrc(ReadOnlySpan<byte> frame)
    {
        if (frame.Length < 4) return false;
        ushort received = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(frame.Length - 2, 2));
        return ModbusCrc.Calc(frame[..^2]) == received;
    }
}
