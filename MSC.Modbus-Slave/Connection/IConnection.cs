namespace MSC.Modbus_Slave.Connection
{
    public interface IConnection : IDisposable
    {
        void Start();
        void Stop();
    }
}