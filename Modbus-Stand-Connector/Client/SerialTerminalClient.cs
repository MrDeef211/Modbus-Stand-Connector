using Microsoft.Extensions.Logging;
using System.IO.Ports;
using System.Text;
using Modbus_Stand_Connector.Services;
using MSC.Modbus_Slave.Model;

namespace Modbus_Stand_Connector.StandClient
{
    internal class SerialTerminalClient(IRegisterParser parser, StandConfiguration configuration, ILogger<SerialTerminalClient>? logger = null) : IClient
    {        
        private readonly IRegisterParser _parser = parser;
        private readonly StringBuilder _line = new(configuration.LineCapacity);
        private readonly Lock _sync = new();
        private SerialPort? _port;
        private Thread? _thread;
        private volatile bool _running;

        public void Start()
        {
            lock (_sync)
            {
                if (_running) return;
                _port = new SerialPort(
                    configuration.StandPortName, 
                    configuration.BaudRate, 
                    configuration.Parity, 
                    configuration.DataBits, 
                    (StopBits)configuration.StopBits)
                {
                    Handshake = configuration.Handshake,
                    Encoding = Encoding.GetEncoding(configuration.Encoding), 
                    ReadTimeout = 500,                  
                    WriteTimeout = 500,
                };
                _port.Open();
                _port.DtrEnable = true;
                _port.RtsEnable = true;
                _line.Clear();

                _running = true;
                _thread = new Thread(ReceiveLoop) { IsBackground = true, Name = $"{configuration.StandPortName}TerminalClient" };
                _thread.Start();
                logger?.LogInformation("Подключение к прибору открыто: {PortName}", configuration.StandPortName);
            }
        }

        public void Stop()
        {
            lock (_sync)
            {
                _running = false;
                _thread?.Join(TimeSpan.FromSeconds(2));
                _thread = null;
                if (_port?.IsOpen == true) _port.Close();
                _port?.Dispose();
                _port = null;
                logger?.LogInformation("Подключение к прибору закрыто.");
            }
        }

        public void Dispose() => Stop();

        private void ReceiveLoop()
        {
            var buf = new char[256];
            while (_running)
            {
                try
                {
                    int n = _port!.Read(buf, 0, buf.Length);
                    for (int i = 0; i < n; i++)
                    {
                        if (buf[i] == '\n')
                        {
                            string receivedLine = _line.ToString();
                            logger?.LogDebug("Получена строка от стенда ({PortName}): {Line}", configuration.StandPortName, receivedLine);
                            _parser.Parse(receivedLine);
                            _line.Clear();
                        }
                        else if (buf[i] != '\r') 
                            _line.Append(buf[i]);
                    }
                }
                catch (TimeoutException)
                {
                }
                catch (Exception ex) when (_running)
                {
                    logger?.LogWarning(ex, "Ошибка чтения из COM-порта {PortName}.", configuration.StandPortName);
                    _line.Clear();
                    Thread.Sleep(100);
                }
            }
        }
    }
}
