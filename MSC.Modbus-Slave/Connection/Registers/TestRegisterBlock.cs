using System;
using System.Collections.Generic;
using System.Text;

namespace MSC.Modbus_Slave.Connection.Registers
{
    public class TestRegisterBlock : IRegisters
    {
        private readonly ushort[] _data;
        static ReaderWriterLockSlim _sync = new ReaderWriterLockSlim();

        public TestRegisterBlock(int count)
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
                    Console.WriteLine($"Блок {index} записан значением {value}");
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
                Console.WriteLine($"Блоки записаны значениями {values[0]}, {values[1]}, {values[2]}, {values[3]}, {values[4]}, {values[5]}, {values[6]}, {values[7]}, {values[8]}, {values[9]}, {values[10]}, {values[11]}");
                values.CopyTo(_data);
            }
            finally
            {
                _sync.ExitWriteLock();
            }
        }
    }
}
