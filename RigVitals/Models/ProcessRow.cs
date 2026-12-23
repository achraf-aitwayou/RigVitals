using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace RigVitals.Models;

/// <summary>
/// One row of the process monitor. CPU % is normalized across all logical cores
/// (100% == one fully busy core set == 100% of total machine capacity).
/// </summary>
public sealed class ProcessRow : INotifyPropertyChanged
{
    private double _cpuPercent;
    private double _memoryMb;

    public ProcessRow(int id, string name)
    {
        Id = id;
        Name = name;
    }

    public int Id { get; }

    public string Name { get; }

    public double CpuPercent
    {
        get => _cpuPercent;
        set => SetField(ref _cpuPercent, value);
    }

    public double MemoryMb
    {
        get => _memoryMb;
        set => SetField(ref _memoryMb, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}