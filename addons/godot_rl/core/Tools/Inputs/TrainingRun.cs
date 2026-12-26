using System;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>A run's folder at one moment: its name, state and metrics so far.</summary>
public sealed class TrainingRun
{
    public string Folder => throw new NotImplementedException();
    public string Name => throw new NotImplementedException();
    public bool IsLive => throw new NotImplementedException();

    public bool Has(Metric metric) => throw new NotImplementedException();

    /// <summary>The metric over the run's steps; empty when the run has none.</summary>
    public Series Of(Metric metric) => throw new NotImplementedException();
}
