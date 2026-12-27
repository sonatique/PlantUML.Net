namespace Sonatique.PlantUml.Graphlib;

/// <summary>
///     A string-keyed map that enumerates its keys in the order of the own keys of a JavaScript object.
/// </summary>
/// <remarks>
///     ECMAScript orders the own string keys of an ordinary object with the array indexes first, in ascending numeric
///     order, then every other key in the order it was added; a key that is removed and added again moves to the end.
///     graphlib keeps its nodes, children, predecessors and successors in such objects and dagre iterates them, so the
///     port keeps this order to make the same choices. An array index is the canonical decimal form of an integer from 0
///     to 2<sup>32</sup> - 2 (<c>"0"</c>, <c>"7"</c>, <c>"4294967294"</c>, but not <c>"07"</c>, <c>"-1"</c> or
///     <c>"1.5"</c>). <see cref="Keys"/> and <see cref="Values"/> return snapshots, so the map may change while they are
///     iterated, as lodash's <c>_.keys</c> allows.
/// </remarks>
/// <typeparam name="TValue">The value type.</typeparam>
internal sealed class ObjectKeyMap<TValue>
{
    /// <summary>The greatest array index (2<sup>32</sup> - 2).</summary>
    private const uint MaxArrayIndex = uint.MaxValue - 1;

    /// <summary>The most entries that are searched one by one; most maps of a graph hold one or two.</summary>
    private const int MaxSearched = 8;

    /// <summary>The entries in insertion order; a removed one has no key until the next clean-up.</summary>
    private (string? Key, TValue Value)[] _entries = [];

    /// <summary>The number of entries in use, removed ones included.</summary>
    private int _end;

    /// <summary>The place of every key, once the entries are too many to search.</summary>
    private Dictionary<string, int>? _places;

    /// <summary>Whether a key was ever an array index, so that the keys need sorting.</summary>
    private bool _hasIndexes;

    /// <summary>
    ///     Gets the number of keys.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    ///     Gets or sets the value of a key; setting a new key adds it at its place in the key order, setting an existing
    ///     key keeps its place.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The value.</returns>
    /// <exception cref="KeyNotFoundException">Thrown on get when the key is absent.</exception>
    public TValue this[string key]
    {
        get => TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"The key '{key}' is not in the map.");
        set
        {
            var place = Find(key);
            if (place >= 0)
            {
                _entries[place].Value = value;
                return;
            }

            if (_end == _entries.Length)
            {
                MakeRoom();
            }

            _entries[_end] = (key, value);
            _places?.Add(key, _end);
            _end++;
            Count++;
            _hasIndexes |= IsArrayIndex(key, out _);
        }
    }

    /// <summary>
    ///     Gets whether a string is an array index, the keys that JavaScript enumerates first.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="index">The numeric value when it is.</param>
    /// <returns>True when the key is the canonical decimal form of an integer from 0 to 2<sup>32</sup> - 2.</returns>
    public static bool IsArrayIndex(string key, out uint index)
    {
        index = 0;

        // Canonical form: digits only, no leading zero except "0" itself, at most ten digits
        if (key.Length is 0 or > 10 || (key.Length > 1 && key[0] == '0'))
        {
            return false;
        }

        ulong value = 0;
        foreach (var c in key)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }

            value = (value * 10) + (ulong)(c - '0');
        }

        if (value > MaxArrayIndex)
        {
            return false;
        }

        index = (uint)value;
        return true;
    }

    /// <summary>
    ///     Gets whether a key is present.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>True when present.</returns>
    public bool ContainsKey(string key) => Find(key) >= 0;

    /// <summary>
    ///     Gets the value of a key when present.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value, or the default when absent.</param>
    /// <returns>True when present.</returns>
    public bool TryGetValue(string key, out TValue value)
    {
        var place = Find(key);
        value = place >= 0 ? _entries[place].Value : default!;
        return place >= 0;
    }

    /// <summary>
    ///     Removes a key, as the JavaScript <c>delete</c> operator does.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>True when the key was present.</returns>
    public bool Remove(string key)
    {
        var place = Find(key);
        if (place < 0)
        {
            return false;
        }

        _entries[place] = default;
        _places?.Remove(key);
        Count--;
        return true;
    }

    /// <summary>
    ///     Gets a snapshot of the keys in JavaScript key order.
    /// </summary>
    /// <returns>The keys.</returns>
    public string[] Keys() => Snapshot(entry => entry.Key!);

    /// <summary>
    ///     Gets a snapshot of the values in JavaScript key order.
    /// </summary>
    /// <returns>The values.</returns>
    public TValue[] Values() => Snapshot(entry => entry.Value);

    /// <summary>
    ///     Gets something of every entry, in the order of the keys.
    /// </summary>
    /// <typeparam name="T">The type of the parts.</typeparam>
    /// <param name="part">What to get of an entry.</param>
    /// <returns>The parts.</returns>
    private T[] Snapshot<T>(Func<(string? Key, TValue Value), T> part)
    {
        var parts = new T[Count];
        var i = 0;
        var entries = _entries.AsSpan(0, _end);
        if (_hasIndexes)
        {
            entries = _entries.Take(_end).OrderBy(e => e.Key is not null && IsArrayIndex(e.Key, out var index) ? index : uint.MaxValue).ToArray();
        }

        foreach (var entry in entries)
        {
            if (entry.Key is not null)
            {
                parts[i++] = part(entry);
            }
        }

        return parts;
    }

    /// <summary>
    ///     Finds the place of a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The place in the entries, or -1.</returns>
    private int Find(string key)
    {
        // (the key of a removed entry is null, and a search for null must not find it)
        ArgumentNullException.ThrowIfNull(key);
        if (_places is not null)
        {
            return _places.TryGetValue(key, out var place) ? place : -1;
        }

        for (var i = 0; i < _end; i++)
        {
            if (_entries[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Makes room for one more entry: over the removed ones when they are half of all, else in a larger array.
    /// </summary>
    private void MakeRoom()
    {
        if (_end == 0 || Count > _end / 2)
        {
            Array.Resize(ref _entries, Math.Max(1, 2 * _end));
        }
        else
        {
            _end = 0;
            foreach (var entry in _entries)
            {
                if (entry.Key is not null)
                {
                    _entries[_end++] = entry;
                }
            }

            _places = null;
        }

        if (_places is null && _entries.Length > MaxSearched)
        {
            _places = new Dictionary<string, int>(_entries.Length, StringComparer.Ordinal);
            for (var i = 0; i < _end; i++)
            {
                if (_entries[i].Key is { } key)
                {
                    _places.Add(key, i);
                }
            }
        }
    }
}
