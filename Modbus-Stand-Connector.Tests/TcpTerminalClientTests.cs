using Modbus_Stand_Connector.Services;
using Modbus_Stand_Connector.StandClient;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class TcpTerminalClientTests
{
    [Fact]
    public async Task Start_ReceivesTm12LinesOverTcpAndUpdatesRegisters()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var registers = new RegisterBlock(48);
        var parser = new TM12MessageParser(registers);
        var configuration = new StandConfiguration
        {
            IP = IPAddress.Loopback,
            Port = port,
            Encoding = 65001,
            LineCapacity = 96,
            IndicationsCount = 12
        };
        using var client = new TcpTerminalClient(parser, configuration);
        Task<TcpClient> acceptTask = listener.AcceptTcpClientAsync();

        try
        {
            client.Start();
            using TcpClient server = await acceptTask.WaitAsync(TimeSpan.FromSeconds(5));
            NetworkStream stream = server.GetStream();
            byte[] first = Encoding.ASCII.GetBytes("12:34:56  23.50");
            byte[] rest = Encoding.ASCII.GetBytes(
                "  -5.00   1.00   2.00   3.00   4.00   5.00   6.00   7.00   8.00   9.00  10.00\r\n");
            await stream.WriteAsync(first);
            await Task.Delay(50);
            await stream.WriteAsync(rest);

            await WaitForRegisterAsync(registers);
            Span<byte> bytes = stackalloc byte[8];
            for (int i = 0; i < 4; i++)
                BinaryPrimitives.WriteUInt16BigEndian(bytes.Slice(i * 2, 2), registers[i]);
            Assert.Equal(23.5, BinaryPrimitives.ReadDoubleBigEndian(bytes));
        }
        finally
        {
            client.Stop();
            listener.Stop();
        }
    }

    private static async Task WaitForRegisterAsync(RegisterBlock registers)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (registers.GetAll().AsSpan(0, 4).ToArray().All(value => value == 0))
        {
            await Task.Delay(20, timeout.Token);
        }
    }
}
