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
    const string defaultPath = "Config.ini";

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

        string path = (args.Length > 0 && File.Exists(args[0])) ? args[0] : defaultPath;

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        ServiceProvider serviceProvider;
        Configuration configuration;
        try
        {
            // Инициализация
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

        // Запуск работы
        connection.Start();
        client.Start();
        logger.LogInformation("Клиент стенда и Modbus slave запущены.");
        string endpoint = configuration.ModbusType == ModbusConnectionType.Serial
            ? configuration.ModbusPortName
            : $"{configuration.IP}:{configuration.Port}";
        Console.WriteLine($"Slave запущен: {configuration.ModbusType}, " +
            $"{endpoint}, адрес {configuration.Id}, регистров: {configuration.Stand.IndicationsCount * 4}");
        Console.WriteLine("Нажмите Esc для выхода.");

        while (true)
        {
            var keyInfo = Console.ReadKey(intercept: true);
            if (keyInfo.Key == ConsoleKey.Escape)
            {
                Console.WriteLine("Вы уверены? \nEnter - Да \nEsc - Отмена");
                keyInfo = Console.ReadKey(intercept: true);
                if (keyInfo.Key == ConsoleKey.Enter)
                    break;
                else
                {
                    Console.Write($"\x1b[{3}A" + "\r" + new string(' ', Console.WindowWidth - 1) + "\r");
                    Console.Write($"\x1b[{1}B" + "\r" + new string(' ', Console.WindowWidth - 1) + "\r");
                    Console.Write($"\x1b[{1}B" + "\r" + new string(' ', Console.WindowWidth - 1) + "\r");
                    Console.Write($"\x1b[{3}A");
                }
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
            case ConnectionType.Serial:
                services.AddSingleton<IClient, SerialTerminalClient>();
                break;

            default:
                throw new InvalidDataException(
                    $"Неизвестный тип соединения '{configuration.StandType}'.");
        }

        switch (configuration.ModbusType)
        {
            case ModbusConnectionType.Tcp:
                services.AddSingleton<IConnection, ModbusTcpSlave>();
                break;
            case ModbusConnectionType.Udp:
                services.AddSingleton<IConnection, ModbusUdpSlave>();
                break;
            case ModbusConnectionType.Serial:
                services.AddSingleton<IConnection, ModbusSerialSlave>();
                break;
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
