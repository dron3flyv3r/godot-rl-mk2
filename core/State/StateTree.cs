using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.State;

/// <summary>
/// Named registry of stateful parts under explicit stable names. Checkpoints, preflight and worker sync
/// all save and load through it.
/// </summary>
public sealed class StateTree : IStateful
{
    public static readonly DiagnosticCode Duplicate = new("state.duplicate");
    public static readonly DiagnosticCode Unregistered = new("state.unregistered");

    public T Add<T>(string stableName, T part, bool optional = false) where T : IStateful => throw new NotImplementedException();
    public StateTree Child(string stableName) => throw new NotImplementedException();
    public IEnumerable<(string Path, ISyncedStatistic Statistic)> Synced => throw new NotImplementedException();

    /// <summary>Reports fields of <paramref name="owner"/> that hold a module, optimizer or stateful part not in this tree.</summary>
    public void CheckRegistered(object owner, string ownerName, DiagnosticList diagnostics) => throw new NotImplementedException();

    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();
}
