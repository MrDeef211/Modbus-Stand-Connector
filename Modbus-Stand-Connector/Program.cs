using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Modbus_Stand_Connector.Logging;
using Modbus_Stand_Connector.Services;
using Modbus_Stand_Connector.StandClient;
using MSC.Modbus_Slave.Connection;
using MSC.Modbus_Slave.Connection.ModbusIP;
using MSC.Modbus_Slave.Connection.ModbusRtu;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Text;

namespace Modbus_Stand_Connector;

public class Programm
{
    private const string DefaultPath = "Config.ini";

    public static void Main(string[] args)
    {
        using var fileLoggerProvider = new FileLoggerProvider(
            Path.Combine(AppContext.BaseDirectory, "Logs"),
            LogSettingsReader.ReadMinimumLevel());
        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.ClearProviders();
            builder.AddProvider(fileLoggerProvider);
        });
        ILogger logger = loggerFactory.CreateLogger("Program");
        logger.LogInformation("Программа запущена. Папка логов: {LogsDirectory}",
            Path.GetDirectoryName(fileLoggerProvider.CurrentFilePath));

        string path = (args.Length > 0 && File.Exists(args[0])) ? args[0] : DefaultPath;

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        ServiceProvider serviceProvider;
        Configuration configuration;
        try
        {
            serviceProvider = InitializeServises(path, loggerFactory);
            configuration = serviceProvider.GetRequiredService<Configuration>();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка инициализации: {ErrorMessage}", ex.Message);
            Console.WriteLine(ex.Message);
            return;
        }

        IConnection connection = serviceProvider.GetRequiredService<IConnection>();
        IClient client = serviceProvider.GetRequiredService<IClient>();

        connection.Start();
        client.Start();
        logger.LogInformation("Клиент стенда и Modbus slave запущены.");
        string endpoint = $"{configuration.IP}:{configuration.Port}";
#if SERIAL_SUPPORTED
        if (configuration.ModbusType == ModbusConnectionType.Serial &&
            configuration is SerialConfiguration serialConfiguration)
        {
            endpoint = serialConfiguration.ModbusPortName;
        }
#endif
        Console.WriteLine($"Slave запущен: {configuration.ModbusType}, " +
            $"{endpoint}, адрес {configuration.Id}, регистров: {configuration.Stand.IndicationsCount * 4}");
        Console.WriteLine("Нажмите Esc для выхода.");

        while (true)
        {
            var keyInfo = Console.ReadKey(intercept: true);
            if (keyInfo.Key == ConsoleKey.Escape)
            {
                int confirmationLine = Console.CursorTop;

                Console.WriteLine("Вы уверены? \nEnter - Да \nEsc - Отмена");
                keyInfo = Console.ReadKey(intercept: true);

                if (keyInfo.Key == ConsoleKey.Enter)
                    break;

                for (int line = 0; line < 3; line++)
                {
                    Console.SetCursorPosition(0, confirmationLine + line);
                    Console.Write(new string(' ', Console.WindowWidth - 1));
                }

                Console.SetCursorPosition(0, confirmationLine);
            }
        }
        client.Stop();
        connection.Stop();
        logger.LogInformation("Клиент стенда и Modbus slave остановлены. Завершение программы.");
        serviceProvider.Dispose();
    }

    private static ServiceProvider InitializeServises(string path, ILoggerFactory loggerFactory)
    {
        Configuration configuration = ConfigurationReader.ReadConfiguration(path);

        var services = new ServiceCollection();

        services.AddSingleton(loggerFactory);
        services.AddLogging();
        services.AddSingleton(configuration);
        services.AddSingleton(configuration.Stand);
#if SERIAL_SUPPORTED
        if (configuration is SerialConfiguration serialConfiguration)
            services.AddSingleton(serialConfiguration);
        if (configuration.Stand is SerialStandConfiguration serialStand)
            services.AddSingleton(serialStand);
#endif

        services.AddSingleton<IRegisters>(sp => new RegisterBlock(
            configuration.Stand.IndicationsCount * 4,
            sp.GetRequiredService<ILoggerFactory>().CreateLogger<RegisterBlock>()));

        switch (configuration.StandType.ToUpperInvariant())
        {
            case "TM12":
                services.AddSingleton<IRegisterParser, TM12MessageParser>();
                break;

            default:
                throw new InvalidDataException(
                    $"Неизвестный тип стенда '{configuration.StandType}'.");
        }

        switch (configuration.ConnectionType)
        {
#if SERIAL_SUPPORTED
            case ConnectionType.Serial:
                services.AddSingleton<IClient, SerialTerminalClient>();
                break;
#endif
            case ConnectionType.Tcp:
                services.AddSingleton<IClient, TcpTerminalClient>();
                break;

            default:
                throw new InvalidDataException(
                    $"Тип соединения стенда '{configuration.ConnectionType}' не поддерживается этой сборкой.");
        }

        switch (configuration.ModbusType)
        {
            case ModbusConnectionType.Tcp:
                services.AddSingleton<IConnection, ModbusTcpSlave>();
                break;
            case ModbusConnectionType.Udp:
                services.AddSingleton<IConnection, ModbusUdpSlave>();
                break;
#if SERIAL_SUPPORTED
            case ModbusConnectionType.Serial:
                services.AddSingleton<IConnection, ModbusSerialSlave>();
                break;
#endif
            case ModbusConnectionType.RtuOverTcp:
                services.AddSingleton<IConnection, ModbusRtuOverTcpSlave>();
                break;
            case ModbusConnectionType.RtuOverUdp:
                services.AddSingleton<IConnection, ModbusRtuOverUdpSlave>();
                break;
            default:
                throw new InvalidDataException(
                    $"Неизвестный тип подключения Modbus '{configuration.ModbusType}'.");
        }

        return services.BuildServiceProvider();
    }
}
