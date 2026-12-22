using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RigVitals.Models;

namespace RigVitals.ViewModels;

/// <summary>
/// Process monitor rows. Rows are stable per PID and update in place; the view
/// re-sorts by CPU % on every snapshot.
/// </summary>
public sealed partial class ProcessViewModel : ObservableObject
{
    public ObservableCollection<ProcessRow> Rows { get; } = [];

    private readonly Dictionary<int, ProcessRow> _byId = [];

    public void Apply(MonitorSnapshot snapshot)
    {
        var liveIds = new HashSet<int>(snapshot.Processes.Count);

        foreach (ProcessRow row in snapshot.Processes)
        {
            liveIds.Add(row.Id);
            if (!_byId.ContainsKey(row.Id))
            {
                _byId[row.Id] = row;
                Rows.Add(row);
            }
        }

        var dead = new List<int>();
        foreach (KeyValuePair<int, ProcessRow> pair in _byId)
        {
            if (!liveIds.Contains(pair.Key))
                dead.Add(pair.Key);
        }
        foreach (int pid in dead)
        {
            if (_byId.Remove(pid, out ProcessRow? row))
            {
                int index = Rows.IndexOf(row);
                if (index >= 0)
                    Rows.RemoveAt(index);
            }
        }

        Updated?.Invoke();
    }

    /// <summary>Raised after every Apply() so views can re-sort/refresh.</summary>
    public event Action? Updated;
}