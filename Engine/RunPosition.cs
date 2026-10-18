using System.Diagnostics;
using Keyloom.Models;

namespace Keyloom.Engine;

/// <summary>
/// Where a playing sequence is, for the running card's details: the run, the step and how long it takes, and the repeats it is in.
/// Times are <see cref="Stopwatch.GetTimestamp"/> values, so the card can count down between steps.
/// </summary>
/// <param name="Run">The run playing, from 1.</param>
/// <param name="Runs">How many runs the macro plays; 0 until it is stopped.</param>
/// <param name="Step">The step's number in the editor's list, from 1; 0 for a wait a group adds between steps.</param>
/// <param name="Steps">How many numbered steps the list has.</param>
/// <param name="Played">Steps played in this run so far, counting this one.</param>
/// <param name="Total">Steps one run plays; an estimate when <paramref name="Rough"/>.</param>
/// <param name="Rough">True when a repeat for a time or an If makes <paramref name="Total"/> a guess.</param>
public sealed record RunPosition(long Run, long Runs, int Step, int Steps, MacroAction Action, long Played, long Total, bool Rough,
    long StartedAt, IReadOnlyList<RunPosition.Repeat> Repeats)
{
    /// <summary>A repeat that is playing: its pass from 1, how many it plays (0 for a time), and when its time is up.</summary>
    public sealed record Repeat(string Name, int Pass, int Passes, long EndsAt);

    /// <summary>Milliseconds until the next step starts, or null when the step takes no set time, like a click or a look.</summary>
    public double? NextInMs(long now)
    {
        int ms = Action.DurationMs;
        if (ms <= 0) return null;
        return Math.Max(0, ms - Stopwatch.GetElapsedTime(StartedAt, now).TotalMilliseconds);
    }
}

/// <summary>What <see cref="RunPosition"/> needs from a sequence, worked out once per start.</summary>
internal sealed class StepMap
{
    private readonly Dictionary<MacroAction, int> _numbers = new(ReferenceEqualityComparer.Instance);
    private readonly int _steps;
    private readonly long _total;
    private readonly bool _rough;
    public StepMap(IReadOnlyList<MacroAction> steps)
    {
        foreach (var a in steps)
            if (!a.IsGroupMarker) _numbers.TryAdd(a, ++_steps);
        _total = StepGroups.PlayedCount(steps);
        _rough = steps.Any(a => a.ActionType == MacroActionType.GroupStart && (a.ForMs > 0 || a.Block != BlockKind.Group));
    }
    public RunPosition At(long run, long runs, MacroAction step, long played, StepGroups.PlayTrace trace, Stopwatch runClock)
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = runClock.Elapsed.TotalMilliseconds;
        var repeats = trace.Groups.Where(g => g.Group.Block == BlockKind.Group && g.Group.Repeats)
            .Select(g => new RunPosition.Repeat(g.Group.GroupName, g.Pass, g.Group.ForMs > 0 ? 0 : g.Group.Runs,
                g.Group.ForMs > 0 ? now + (long)((g.BeganMs + g.Group.ForMs - elapsed) * Stopwatch.Frequency / 1000) : 0))
            .ToList();
        return new(run, runs, _numbers.GetValueOrDefault(step), _steps, step, played, _total, _rough, now, repeats);
    }
}
