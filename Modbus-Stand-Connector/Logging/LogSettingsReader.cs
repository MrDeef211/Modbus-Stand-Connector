using IniParser;
using Microsoft.Extensions.Logging;
using System.Text;

namespace Modbus_Stand_Connector.Logging;

internal static class LogSettingsReader
{
    public const string DefaultFileName = "LogConfig.ini";
    public const LogLevel DefaultMinimumLevel = LogLevel.Information;

    public static LogLevel ReadMinimumLevel(string? path = null)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, DefaultFileName);
        if (!File.Exists(path))
            return DefaultMinimumLevel;

        try
        {
            var parser = new FileIniDataParser();
            var data = parser.ReadFile(path, Encoding.UTF8);
            string? value = data["Log"]?["MinLevel"];

            if (string.IsNullOrWhiteSpace(value))
                return DefaultMinimumLevel;

            if (Enum.TryParse<LogLevel>(value.Trim(), ignoreCase: true, out var level)
                && Enum.IsDefined(level))
                return level;

            Console.WriteLine(
                $"Предупреждение: в файле '{path}' поле [Log] MinLevel='{value}' некорректно. " +
                $"Используется значение по умолчанию: {DefaultMinimumLevel}.");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"Предупреждение: не удалось прочитать '{path}': {ex.Message}. " +
                $"Используются настройки логирования по умолчанию.");
        }

        return DefaultMinimumLevel;
    }
}
