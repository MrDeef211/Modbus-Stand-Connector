using Microsoft.Extensions.Logging;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using MSC.Modbus_Slave.Registers;

namespace Modbus_Stand_Connector.Services
{
    public class TM12MessageParser(IRegisters registers, ILogger<TM12MessageParser>? logger = null) : IRegisterParser
    {
        private const double CodeAbsent = double.NaN;  

        private readonly IRegisters _registers = registers;
        private TimeSpan _lastTime;

        public void Parse(string line)
        {
            if (!TryParseRow(line, out var time, out var channels))
            {
                logger?.LogDebug("Строка ТМ-12 не разобрана (служебная или неверный формат): {Line}", line);
                return;
            }

            _lastTime = time;

            ushort[] all = _registers.GetAll();
            Span<ushort> number = stackalloc ushort[4];
            for(int ch = 0; ch < 12; ch++)
            {
                switch (channels[ch].State)
                {
                    case ChannelState.Ok:
                        WriteDouble(channels[ch].Value, number);
                        break;
                    case ChannelState.Error:
                        all.AsSpan(ch * 4, 4).CopyTo(number);
                        break;
                    default:
                        WriteDouble(CodeAbsent, number);
                        break;
                }
                number.CopyTo(all.AsSpan(ch * 4, 4));
            }
            _registers.SetAll(all);
            logger?.LogDebug("Строка ТМ-12 разобрана: время {Time}, обработано каналов: 12, регистры 0–{LastRegister} обновлены.",
                time.ToString(@"hh\:mm\:ss"), all.Length - 1);
        }

        /// <summary>
        /// Обратная операция: каноническая строка ТМ-12 из текущих регистров (для логов/тестов).
        /// </summary>
        public string Format()
        {
            var sb = new StringBuilder(capacity: 94);
            sb.Append(_lastTime.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture));

            ushort[] all = _registers.GetAll();
            for (int ch = 0; ch < 12; ch++)
            {
                double value = ReadDouble(all.AsSpan(ch * 4, 4));
                string field = value switch
                {
                    CodeAbsent => "      ",
                    _ => value.ToString("F2", CultureInfo.InvariantCulture).PadLeft(6),
                };
                sb.Append(' ').Append(field);
            }
            return sb.ToString();
        }

        private double ReadDouble(Span<ushort> numbers)
        {
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteUInt16BigEndian(bytes.Slice(0, 2), numbers[0]);
            BinaryPrimitives.WriteUInt16BigEndian(bytes.Slice(2, 2), numbers[1]);
            BinaryPrimitives.WriteUInt16BigEndian(bytes.Slice(4, 2), numbers[2]);
            BinaryPrimitives.WriteUInt16BigEndian(bytes.Slice(6, 2), numbers[3]);
            return BinaryPrimitives.ReadDoubleBigEndian(bytes);
        }

        private void WriteDouble(double value, Span<ushort> numbers)
        {
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteDoubleBigEndian(bytes, value);
            numbers[0] = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(0, 2));
            numbers[1] = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(2, 2));
            numbers[2] = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(4, 2));
            numbers[3] = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(6, 2));
        }

        private enum ChannelState { Ok, Error, Absent }
        private readonly record struct Channel(ChannelState State, double Value);

        private static bool TryParseRow(string line, out TimeSpan time, [NotNullWhen(true)] out Channel[]? channels)
        {
            channels = new Channel[12];
            time = default;
            line = line.TrimEnd('\r', '\n');

            if (line.Length < 9 || line[0] == '<') return false;  
            if (!TimeSpan.TryParse(line.AsSpan(0, 8), CultureInfo.InvariantCulture, out time))
                return false;

            string padded = line.PadRight(94);
            for (int i = 0; i < 12; i++)
            {
                string field = padded.Substring(9 + i * 7, 6);
                if (field == "******")
                    channels[i] = new Channel(ChannelState.Error, 0);
                else if (field.Trim().Length == 0)
                    channels[i] = new Channel(ChannelState.Absent, 0);
                else if (double.TryParse(field.Trim(), NumberStyles.Float,
                             CultureInfo.InvariantCulture, out double v))
                    channels[i] = new Channel(ChannelState.Ok, v);
                else
                {
                    channels = null;
                    return false;
                }
                    
            }
            return true;
        }
    }
}
