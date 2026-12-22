namespace RigVitals.Models;

/// <summary>
/// Fixed-capacity ring buffer of doubles used for rolling averages.
/// Pure logic — unit-testable without any WPF or hardware dependencies.
/// </summary>
public sealed class RollingWindow
{
    private readonly double[] _buffer;
    private int _head;
    private int _count;

    public RollingWindow(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
        _buffer = new double[capacity];
    }

    public int Capacity => _buffer.Length;

    /// <summary>Number of valid samples currently stored (<= Capacity).</summary>
    public int Count => _count;

    /// <summary>Mean of all stored samples, or NaN when empty.</summary>
    public double Average
    {
        get
        {
            if (_count == 0)
                return double.NaN;
            double sum = 0;
            for (int i = 0; i < _count; i++)
                sum += _buffer[i];
            return sum / _count;
        }
    }

    /// <summary>Adds a sample, overwriting the oldest when full.</summary>
    public void Add(double value)
    {
        _buffer[_head] = value;
        _head = (_head + 1) % _buffer.Length;
        if (_count < _buffer.Length)
            _count++;
    }

    public void Clear()
    {
        Array.Clear(_buffer);
        _head = 0;
        _count = 0;
    }

    /// <summary>Returns the stored samples in insertion order (oldest first).</summary>
    public IReadOnlyList<double> Snapshot()
    {
        var result = new double[_count];
        for (int i = 0; i < _count; i++)
        {
            // Logical index 0 == oldest stored sample.
            int physical = (_head - _count + i + _buffer.Length) % _buffer.Length;
            result[i] = _buffer[physical];
        }
        return result;
    }
}