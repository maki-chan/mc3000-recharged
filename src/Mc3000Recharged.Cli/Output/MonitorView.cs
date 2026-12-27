using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Protocol;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Mc3000Recharged.Cli.Output;

/// <summary>Collects readings and shows the latest state of all slots.</summary>
internal sealed class MonitorView(bool simulated, TableBorder border)
{
    #region Fields

    private readonly LiveData?[] _slots = new LiveData?[Mc3000Client.SlotCount];
    private readonly string?[] _errors = new string?[Mc3000Client.SlotCount];
    private DateTimeOffset? _lastUpdate;

    #endregion

    #region Internal Methods

    /// <summary>Keeps the last measurement of a slot if the new reading failed, and remembers the reason.</summary>
    internal void Update(SlotReading reading)
    {
        _slots[reading.Slot] = reading.Data ?? _slots[reading.Slot];
        _errors[reading.Slot] = reading.Error?.Message;
        _lastUpdate = reading.Timestamp;
    }

    internal IRenderable Render()
    {
        var state = _lastUpdate is { } time ? $"Updated {time.ToLocalTime():HH:mm:ss}" : "Waiting for data";
        var rows = new List<IRenderable>
        {
            new Text(simulated ? "MC3000 (simulated)" : "MC3000", Theme.Heading),
            SlotTable.Create(_slots, border),
            new Text($"{state}, stop with Ctrl+C", Theme.Muted),
        };

        for (var slot = 0; slot < _errors.Length; slot++)
        {
            if (_errors[slot] is { } error)
            {
                rows.Add(new Text($"Warning: Slot {slot + 1}: {error}", Theme.Warning));
            }
        }

        return new Rows(rows);
    }

    #endregion
}
