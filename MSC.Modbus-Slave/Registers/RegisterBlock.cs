using Microsoft.Extensions.Logging;
namespace MSC.Modbus_Slave.Registers;

public sealed class RegisterBlock : IRegisters
{
    private readonly ushort[] _data;
    static ReaderWriterLockSlim _sync = new ReaderWriterLockSlim();

    private readonly ILogger? _logger;

    public RegisterBlock(int count, ILogger? logger = null)
    {
        if (count <= 0)
            throw new ArgumentOutOfRangeException(nameof(count), "Количество регистров должно быть положительным.");
        _data = new ushort[count];
        _logger = logger;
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
                lock (_sync)
                {
                    ushort value = _data[index];
                    _logger?.LogTrace("Прочитан регистр {Index}: {Value}.", index, value);
                    return value;
                }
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
                lock (_sync)
                {
                    _data[index] = value;
                    _logger?.LogTrace("Записан регистр {Index}: {Value}.", index, value);
                }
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
            ushort[] snapshot = (ushort[])_data.Clone();
            _logger?.LogTrace("Прочитаны все регистры ({Count} шт.).", snapshot.Length);
            return snapshot;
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
            _logger?.LogTrace("Перезаписан весь блок регистров ({Count} шт.).", values.Length);
        }
        finally
        {
            _sync.ExitWriteLock();
        }
    }
}
