using Microsoft.Extensions.Logging;
using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Model;
using System.Net.Sockets;
using System.Text;

namespace Modbus_Stand_Connector.StandClient;

/// <summary>
/// Общий построчный приём терминального протокола стенда.
/// </summary>
public abstract class TerminalClientBase : IClient
{
    private readonly IRegisterParser _parser;
    private readonly ILogger? _logger;
    private readonly StringBuilder _line;
    private readonly Encoding _encoding;
    private readonly Lock _sync = new();
    private Stream? _stream;
    private Thread? _thread;
    private volatile bool _running;

    protected TerminalClientBase(
        IRegisterParser parser,
        StandConfiguration configuration,
        ILogger? logger)
    {
        _parser = parser;
        _logger = logger;
        _line = new StringBuilder(configuration.LineCapacity);
        _encoding = Encoding.GetEncoding(configuration.Encoding);
    }

    public abstract void Start();

    protected void StartStream(Stream stream, string endpoint)
    {
        lock (_sync)
        {
            if (_running) return;

            _stream = stream;
            _line.Clear();
            _running = true;
            _thread = new Thread(ReceiveLoop)
            {
                IsBackground = true,
                Name = $"{endpoint}TerminalClient"
            };

            try
            {
                _thread.Start();
            }
            catch
            {
                _running = false;
                _stream = null;
                _thread = null;
                throw;
            }

            _logger?.LogInformation("Подключение к прибору открыто: {Endpoint}", endpoint);
        }
    }

    public virtual void Stop()
    {
        Thread? thread;
        lock (_sync)
        {
            if (!_running && _stream is null) return;

            _running = false;
            try { _stream?.Close(); } catch { }
            _stream = null;
            thread = _thread;
            _thread = null;
        }

        if (thread is not null && thread != Thread.CurrentThread)
            thread.Join(TimeSpan.FromSeconds(2));

        _logger?.LogInformation("Подключение к прибору закрыто.");
    }

    public virtual void Dispose() => Stop();

    private void ReceiveLoop()
    {
        Stream stream = _stream!;
        Decoder decoder = _encoding.GetDecoder();
        var bytes = new byte[256];
        var chars = new char[256];

        try
        {
            while (_running)
            {
                try
                {
                    int read = stream.Read(bytes, 0, bytes.Length);
                    if (read == 0)
                    {
                        if (_running)
                            _logger?.LogWarning("Стенд закрыл соединение.");
                        break;
                    }

                    decoder.Convert(
                        bytes, 0, read,
                        chars, 0, chars.Length,
                        flush: false,
                        out int bytesUsed,
                        out int charsUsed,
                        out _);

                    if (bytesUsed != read)
                        throw new InvalidDataException("Буфер декодера терминального клиента переполнен.");

                    ProcessChars(chars.AsSpan(0, charsUsed));
                }
                catch (TimeoutException)
                {
                }
                catch (IOException ex) when (ex.InnerException is SocketException
                {
                    SocketErrorCode: SocketError.TimedOut
                })
                {
                }
                catch (Exception ex)
                {
                    if (!_running) break;

                    _logger?.LogWarning(ex, "Ошибка чтения терминального протокола стенда.");
                    _line.Clear();
                    Thread.Sleep(100);
                }
            }
        }
        finally
        {
            _running = false;
        }
    }

    private void ProcessChars(ReadOnlySpan<char> chars)
    {
        foreach (char value in chars)
        {
            if (value == '\n')
            {
                string receivedLine = _line.ToString();
                _logger?.LogDebug("Получена строка от стенда: {Line}", receivedLine);
                _parser.Parse(receivedLine);
                _line.Clear();
            }
            else if (value != '\r')
            {
                _line.Append(value);
            }
        }
    }
}
