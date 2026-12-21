namespace MSC.Modbus_Slave.Connection.ModbusRtu;

/// <summary>
/// Потокобезопасный блок регистров Modbus (12, беззнаковые).
/// Единственное место, где хранятся данные — slave его только читает/пишет,
/// а внешний код получает тот же объект через интерфейс IRegisters.
/// </summary>
public sealed class RegisterBlock : IRegisters
{
    private readonly ushort[] _data;
    static ReaderWriterLockSlim _sync = new ReaderWriterLockSlim();

    public RegisterBlock(int count)
    {
        if (count <= 0)
            throw new ArgumentOutOfRangeException(nameof(count), "Количество регистров должно быть положительным.");
        _data = new ushort[count];
    }

    public int Count
    {
        get 
        {
            _sync.EnterReadLock();
            try
            {
                return _data.Length;
            }
            finally
            {
                _sync.ExitReadLock();
            }
        }
    }

    public ushort this[int index]
    {
        get
        {
            _sync.EnterReadLock();
            try
            {
                lock (_sync) return _data[index];
            }
            finally
            {
                _sync.ExitReadLock();
            }
        }
        set
        {
            _sync.EnterWriteLock();
            try
            {
                lock (_sync) _data[index] = value;
            }
            finally
            {
                _sync.ExitWriteLock();
            }
        }
    }

    public ushort[] GetAll()
    {
        _sync.EnterReadLock();
        try
        {
            return (ushort[])_data.Clone();
        }
        finally
        {
            _sync.ExitReadLock();
        }
    }

    public void SetAll(ReadOnlySpan<ushort> values)
    {
        if (values.Length != _data.Length)
            throw new ArgumentException($"Ожидается {_data.Length} регистров, получено {values.Length}.", nameof(values));
        _sync.EnterWriteLock();
        try
        {
            values.CopyTo(_data);
        }
        finally
        {
            _sync.ExitWriteLock();
        }
    }
}
