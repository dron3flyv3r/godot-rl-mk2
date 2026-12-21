using System;
using System.Collections.Generic;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>
/// A lesson goal's windows, one per behavior (episode goals) or one for the whole run (<see cref="Run"/>: metric goals).
/// A goal passes only when every window it judges is full and passes, so a lagging behavior holds the lesson back.
/// </summary>
internal sealed class GoalWindows(int capacity)
{
    /// <summary>The key of the one window a metric goal fills: metrics carry no behavior.</summary>
    public const string Run = "";

    readonly SortedDictionary<string, GoalWindow> _windows = new(StringComparer.Ordinal);

    public int Capacity { get; } = Math.Max(1, capacity);

    public void Add(string key, double value) => Of(key).Add(value);

    /// <summary>
    /// The goal's reading over the windows of <paramref name="keys"/>: the value furthest from passing (NaN while one
    /// is empty, or without keys), the fill of the least filled window and whether all are full and pass.
    /// </summary>
    public (double Value, int Count, bool Passes) Judge(IEnumerable<string> keys, LessonGoal goal)
    {
        double worst = double.NaN;
        int fewest = -1;
        bool passes = true;
        foreach (var key in keys)
        {
            var window = Of(key);
            double mean = window.Mean();
            worst = fewest < 0 ? mean : Worse(mean, worst, goal);
            fewest = fewest < 0 ? window.Count : Math.Min(fewest, window.Count);
            passes &= window.Full && goal.Passes(mean);
        }
        return fewest < 0 ? (double.NaN, 0, false) : (worst, fewest, passes);
    }

    public void Save(StateWriter w)
    {
        var keys = new List<string>(_windows.Keys);
        var counts = new int[keys.Count];
        var values = new List<double>();
        for (int i = 0; i < keys.Count; i++)
        {
            var window = _windows[keys[i]].ToArray();
            counts[i] = window.Length;
            values.AddRange(window);
        }
        w.Text("window_keys", string.Join('\n', keys));
        w.Ints("window_counts", counts);
        w.Doubles("window_values", [.. values]);
    }

    /// <summary>Restores the saved windows, each cut to <see cref="Capacity"/> (its newest values).</summary>
    public void Load(StateReader r)
    {
        _windows.Clear();
        var keys = r.Text("window_keys").Split('\n');
        var counts = r.Ints("window_counts");
        var values = r.Doubles("window_values");
        int at = 0;
        for (int i = 0; i < counts.Length && i < keys.Length; i++)
        {
            int end = Math.Min(at + counts[i], values.Length);
            for (int k = Math.Max(at, end - Capacity); k < end; k++) Add(keys[i], values[k]);
            at = end;
        }
    }

    GoalWindow Of(string key)
    {
        if (!_windows.TryGetValue(key, out var window)) _windows[key] = window = new GoalWindow(Capacity);
        return window;
    }

    /// <summary>NaN (an empty window) is the worst.</summary>
    static double Worse(double a, double b, LessonGoal goal)
    {
        if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
        return goal.Compare == GoalCompare.AtLeast ? Math.Min(a, b) : Math.Max(a, b);
    }
}
