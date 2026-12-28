using Xunit;
using Microsoft.Extensions.Logging;
using Modbus_Stand_Connector.Logging;
using MSC.Modbus_Slave.Connection.ModbusBase;
using MSC.Modbus_Slave.Registers;

namespace Modbus_Stand_Connector.Tests;

public class FileLoggerTests
{
    [Fact]
    public void LogSettingsReader_MissingOrIncompleteFile_UsesDefaults()
    {
        string directory = CreateTempDirectory();
        try
        {
            string missingPath = Path.Combine(directory, "missing.ini");
            Assert.Equal(LogLevel.Information, LogSettingsReader.ReadMinimumLevel(missingPath));

            string incompletePath = Path.Combine(directory, "incomplete.ini");
            File.WriteAllText(incompletePath, "[Log]\n");
            Assert.Equal(LogLevel.Information, LogSettingsReader.ReadMinimumLevel(incompletePath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("Debug", LogLevel.Debug)]
    [InlineData("error", LogLevel.Error)]
    [InlineData("Warning", LogLevel.Warning)]
    [InlineData("Unknown", LogLevel.Information)]
    public void LogSettingsReader_ParsesLevelOrFallsBack(string value, LogLevel expected)
    {
        string path = Path.Combine(Path.GetTempPath(), $"log-{Guid.NewGuid():N}.ini");
        try
        {
            File.WriteAllText(path, $"[Log]\nMinLevel = {value}\n");
            Assert.Equal(expected, LogSettingsReader.ReadMinimumLevel(path));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void FileLoggerProvider_CreatesDirectoryAndFileOnStart_AndFiltersByLevel()
    {
        string root = CreateTempDirectory();
        string logsDirectory = Path.Combine(root, "Logs");
        try
        {
            string? filePath;
            using (var provider = new FileLoggerProvider(logsDirectory, LogLevel.Warning))
            {
                filePath = provider.CurrentFilePath;
                Assert.True(Directory.Exists(logsDirectory));
                Assert.NotNull(filePath);
                Assert.True(File.Exists(filePath));
                Assert.Matches(@"\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}.*\.log$", filePath!);

                var logger = provider.CreateLogger("TestCategory");
                logger.LogInformation("не попадёт в файл");
                logger.LogError("ошибка {Value}", 42);
            }

            string content = File.ReadAllText(filePath!);
            Assert.DoesNotContain("не попадёт в файл", content);
            Assert.Contains("[Error] TestCategory: ошибка 42", content);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FileLoggerProvider_ChecksSizeOnlyEveryHundredEntries()
    {
        string directory = CreateTempDirectory();
        try
        {
            using var provider = new FileLoggerProvider(directory, LogLevel.Trace, 1, TimeSpan.FromDays(1), 100, TimeProvider.System);
            var logger = provider.CreateLogger("Rotation");
            string? firstFile = provider.CurrentFilePath;

            for (int i = 0; i < 99; i++)
                logger.LogInformation("Запись {Index} с достаточно длинным текстом", i);

            Assert.Equal(firstFile, provider.CurrentFilePath);
            Assert.Single(Directory.GetFiles(directory, "*.log"));

            logger.LogInformation("Сотая запись");
            Assert.NotEqual(firstFile, provider.CurrentFilePath);
            Assert.Equal(2, Directory.GetFiles(directory, "*.log").Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FileLoggerProvider_RotatesAfterMoreThanDay_OnVeryNextEntry()
    {
        string directory = CreateTempDirectory();
        try
        {
            var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));
            using var provider = new FileLoggerProvider(directory, LogLevel.Trace, 1024 * 1024, TimeSpan.FromDays(1), 100, timeProvider);
            var logger = provider.CreateLogger("Rotation");
            string? firstFile = provider.CurrentFilePath;

            timeProvider.Advance(TimeSpan.FromHours(25));
            logger.LogInformation("Запись сразу после превышения суток");

            Assert.NotEqual(firstFile, provider.CurrentFilePath);
            Assert.Equal(2, Directory.GetFiles(directory, "*.log").Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }


    [Fact]
    public void ModbusProcessing_WritesDebugAndTraceLogs_WhenEnabled()
    {
        string directory = CreateTempDirectory();
        try
        {
            string? filePath;
            using (var provider = new FileLoggerProvider(directory, LogLevel.Trace))
            {
                filePath = provider.CurrentFilePath;
                var registers = new RegisterBlock(12, provider.CreateLogger("RegisterBlock"));
                var processor = new ModbusRequestProcessor(1, registers, provider.CreateLogger("Processor"));
                processor.Process([1, 0x03, 0, 0, 0, 2]);
            }

            string content = File.ReadAllText(filePath!);
            Assert.Contains("Чтение holding-регистров", content);
            Assert.Contains("Modbus PDU ответа сформирован", content);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"msc-log-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void Advance(TimeSpan value) => _utcNow += value;
    }
}
