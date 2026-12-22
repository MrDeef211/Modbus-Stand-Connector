using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using MSC.Modbus_Slave.Connection.Registers;

namespace Modbus_Stand_Connector.Services
{
    internal class TM12MessageParser(IRegisters registers) : IRegisterParser
    {
        private const ushort BaseAddress = 0;     

        private const double Scale = 100.0;
        private const short CodeError = short.MinValue;  // 0x8000 — ошибка канала ("******")
        private const short CodeAbsent = short.MaxValue;  // 0x7FFF — канал не участвует (6 пробелов)

        private readonly IRegisters _registers = registers;
        private TimeSpan _lastTime;

        public void Parse(string line)
        {
            if (!TryParseRow(line, out var time, out var channels))
                return;

            _lastTime = time;

            ushort[] all = _registers.GetAll();
            for (int ch = 0; ch < 12; ch++)
            {
                short raw = channels[ch].State switch
                {
                    ChannelState.Ok => (short)(channels[ch].Value * Scale),
                    ChannelState.Error => CodeError,
                    _ => CodeAbsent,
                };
                all[ch] = (ushort)raw;
            }
            _registers.SetAll(all);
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
                short raw = (short)all[BaseAddress + ch];
                string field = raw switch
                {
                    CodeError => "******",
                    CodeAbsent => "      ",
                    _ => (raw / Scale).ToString("F2", CultureInfo.InvariantCulture).PadLeft(6),
                };
                sb.Append(' ').Append(field);
            }
            return sb.ToString();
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