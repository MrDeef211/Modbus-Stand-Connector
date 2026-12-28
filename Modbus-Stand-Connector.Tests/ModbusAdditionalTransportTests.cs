using MSC.Modbus_Slave.Connection.ModbusBase;
using MSC.Modbus_Slave.Connection.ModbusIP;
using MSC.Modbus_Slave.Connection.ModbusRtu;
using MSC.Modbus_Slave.Model;
using MSC.Modbus_Slave.Registers;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Modbus_Stand_Connector.Tests;

public class ModbusAdditionalTransportTests
{
    [Fact]
    public async Task Udp_ReadHolding_ReturnsMbapResponse()
    {
        int port = GetFreeUdpPort();
        var registers = new RegisterBlock(12);
        registers.SetAll([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120]);
        using var slave = new ModbusUdpSlave(CreateNetworkConfig(port), registers);
        slave.Start();
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        client.Connect(IPAddress.Loopback, port);

        await client.SendAsync(BuildMbapRequest(7), CancellationToken.None);
        UdpReceiveResult result = await ReceiveAsync(client);
        Assert.Equal((ushort)7, BinaryPrimitives.ReadUInt16BigEndian(result.Buffer));
        Assert.Equal([1, 3, 4, 0, 20, 0, 30], result.Buffer.AsSpan(6).ToArray());
    }

    [Fact]
    public async Task RtuOverTcp_ReadHolding_ReturnsRtuResponse()
    {
        int port = GetFreeTcpPort();
        var registers = new RegisterBlock(12);
        registers.SetAll([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120]);
        using var slave = new ModbusRtuOverTcpSlave(CreateNetworkConfig(port), registers);
        slave.Start();
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        NetworkStream stream = client.GetStream();

        await stream.WriteAsync(AddCrc([1, 3, 0, 1, 0, 2]));
        byte[] response = await ReadExactAsync(stream, 9);
        Assert.Equal([1, 3, 4, 0, 20, 0, 30], response.AsSpan(0, 7).ToArray());
        Assert.Equal(ModbusCrc.Calc(response.AsSpan(0, 7)), BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(7, 2)));
    }

    [Fact]
    public async Task RtuOverUdp_ReadHolding_ReturnsRtuResponse()
    {
        int port = GetFreeUdpPort();
        var registers = new RegisterBlock(12);
        registers.SetAll([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120]);
        using var slave = new ModbusRtuOverUdpSlave(CreateNetworkConfig(port), registers);
        slave.Start();
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        client.Connect(IPAddress.Loopback, port);

        await client.SendAsync(AddCrc([1, 3, 0, 1, 0, 2]), CancellationToken.None);
        UdpReceiveResult result = await ReceiveAsync(client);
        Assert.Equal([1, 3, 4, 0, 20, 0, 30], result.Buffer.AsSpan(0, 7).ToArray());
        Assert.Equal(ModbusCrc.Calc(result.Buffer.AsSpan(0, 7)), BinaryPrimitives.ReadUInt16LittleEndian(result.Buffer.AsSpan(7, 2)));
    }

    private static Configuration CreateNetworkConfig(int port) => new()
    {
        IP = IPAddress.Loopback,
        Port = port,
        Id = 1,
        Timeout = 1000
    };

    private static byte[] BuildMbapRequest(ushort transactionId)
    {
        byte[] pdu = [1, 3, 0, 1, 0, 2];
        var frame = new byte[6 + pdu.Length];
        BinaryPrimitives.WriteUInt16BigEndian(frame, transactionId);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4, 2), (ushort)pdu.Length);
        pdu.CopyTo(frame, 6);
        return frame;
    }

    private static byte[] AddCrc(byte[] pdu)
    {
        var frame = new byte[pdu.Length + 2];
        pdu.CopyTo(frame, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(pdu.Length), ModbusCrc.Calc(pdu));
        return frame;
    }

    private static async Task<UdpReceiveResult> ReceiveAsync(UdpClient client)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        return await client.ReceiveAsync(cts.Token);
    }

    private static async Task<byte[]> ReadExactAsync(Stream stream, int count)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var result = new byte[count];
        int offset = 0;
        while (offset < count)
        {
            int read = await stream.ReadAsync(result.AsMemory(offset), cts.Token);
            if (read == 0) throw new IOException("Соединение закрыто");
            offset += read;
        }
        return result;
    }

    private static int GetFreeTcpPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static int GetFreeUdpPort()
    {
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)client.Client.LocalEndPoint!).Port;
    }
}
