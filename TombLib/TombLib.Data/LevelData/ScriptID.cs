using System;

namespace TombLib.LevelData
{
    public class ScriptIdTable<T> : ICloneable where T : class
    {
        private T[] _table = new T[6000];

        private Exception SetInternal(T @object, uint? previousScriptId, uint? newScriptId)
        {
            if (previousScriptId.HasValue && newScriptId.HasValue && previousScriptId.Value.Equals(newScriptId.Value))
                return null;

            // Check table state
            if (previousScriptId.HasValue)
                if (_table[previousScriptId.Value] != @object)
                    return new ApplicationException("Global script id table is corrupted. This should never happen.");
            if (newScriptId.HasValue)
                if (_table[newScriptId.Value] != null)
                    return new ScriptIdCollisionException { ScriptId = newScriptId.Value, OldObject = _table[newScriptId.Value], NewObject = @object };

            // Update the table to reflect the changes
            if (previousScriptId.HasValue)
                _table[previousScriptId.Value] = null;
            if (newScriptId.HasValue)
                _table[newScriptId.Value] = @object;
            return null;
        }

        public void Update(T @object, uint? previousScriptId, uint? newScriptId)
        {
            lock (_table)
            {
                Exception exception = SetInternal(@object, previousScriptId, newScriptId);
                if (exception != null)
                    throw exception;
            }
        }

        public bool TryUpdate(T @object, uint? previousScriptId, uint? newScriptId)
        {
            lock (_table)
            {
                Exception exception = SetInternal(@object, previousScriptId, newScriptId);
                return exception == null;
            }
        }

        public uint UpdateWithNewId(T @object, uint? previousScriptId)
        {
            lock (_table)
                for (uint i = 0; i < _table.Length; i++)
                    if (_table[i] == null)
                    {
                        Exception exception = SetInternal(@object, previousScriptId, i);
                        if (exception != null)
                            throw exception;
                        return i;
                    }
            throw new ApplicationException("No free slot found inside global scripting id table.");
        }

        public int Length => _table.Length;

        /// <summary>Gets a value indicating whether an object can get a new script ID.</summary>
        public bool HasFreeId
        {
            get
            {
                lock (_table)
                    return Array.IndexOf(_table, null) >= 0;
            }
        }

        public T this[int index]
        {
            get
            {
                if (index >= _table.Length)
                    return null;
                return _table[index];
            }
        }

        public void MergeFrom(ScriptIdTable<T> otherTable, Action<T> resetScriptId)
        {
            if (Length != otherTable.Length)
                throw new ArgumentException();

            for (int i = 0; i < otherTable.Length; ++i)
                if (otherTable._table[i] != null)
                    if (_table[i] == null)
                        _table[i] = otherTable._table[i];
                    else
                        resetScriptId(otherTable._table[i]);
            otherTable._table = null; // Prevent accidental accesses to the old table.
        }

        /// <summary>
        /// Copies the current table entries. Pair it with <see cref="Restore"/>.
        /// </summary>
        public T[] Capture()
        {
            lock (_table)
            {
                return (T[])_table.Clone();
            }
        }

        /// <summary>
        /// Writes the entries of a <see cref="Capture"/> result back into this table, keeping its identity.
        /// An entry whose current object satisfies <paramref name="keepCurrent"/> is left alone. A snapshot entry is only
        /// written when it is empty or its object satisfies <paramref name="canWrite"/>; otherwise the entry is cleared.
        /// </summary>
        public void Restore(T[] snapshot, Predicate<T> keepCurrent, Predicate<T> canWrite)
        {
            if (snapshot.Length != _table.Length)
                throw new ArgumentException("The snapshot does not belong to a table of this size.", nameof(snapshot));

            lock (_table)
            {
                for (int i = 0; i < _table.Length; i++)
                {
                    if (ReferenceEquals(_table[i], snapshot[i]))
                        continue;

                    if (_table[i] != null && keepCurrent(_table[i]))
                        continue;

                    _table[i] = snapshot[i] == null || canWrite(snapshot[i]) ? snapshot[i] : null;
                }
            }
        }

        public ScriptIdTable<T> Clone() => new ScriptIdTable<T> { _table = (T[])_table.Clone() };
        object ICloneable.Clone() => Clone();
    }

    public class ScriptIdCollisionException : ApplicationException
    {
        public uint ScriptId { get; set; }
        public object OldObject { get; set; }
        public object NewObject { get; set; }
        public override string Message => "Global scripting id table slot " + ScriptId + " is already full! " +
            "(Currently occupied by " + (OldObject.ToString() ?? "<NULL>") + ", needed for " + (NewObject.ToString() ?? "<NULL>") + ")";
    }

    public interface IHasScriptID
    {
        uint? ScriptId { get; set; }
        void AllocateNewScriptId();
        bool TrySetScriptId(uint? newScriptId);
    }
}
