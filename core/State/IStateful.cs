namespace GodotRL.State;

/// <summary>Everything that must survive a checkpoint, a worker sync or preflight's save-and-resume.</summary>
public interface IStateful
{
    void Save(StateWriter w);
    void Load(StateReader r);
}

/// <summary>Statistics merged across processes (running observation statistics).</summary>
public interface ISyncedStatistic
{
    /// <summary>Writes what changed since the last call (or load), then forgets it.</summary>
    void WriteDelta(StateWriter w);
    void MergeDelta(StateReader r);
}

/// <summary>On a field of an algorithm, store or module: the unregistered-part check does not report it.</summary>
[System.AttributeUsage(System.AttributeTargets.Field)]
public sealed class NotSavedAttribute : System.Attribute { }
