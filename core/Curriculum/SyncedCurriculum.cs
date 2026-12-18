using System;
using GodotRL.Distributed;
using GodotRL.Distributed.Sync;
using GodotRL.Training;

namespace GodotRL.Curriculum;

/// <summary>
/// A curriculum across processes: decided where training happens, followed where the scene runs. Where training happens
/// (one process, a learner) <see cref="Sessions"/> owns the controller, and each new table it draws from is published
/// under <see cref="Key"/> (<see cref="PublishChanges"/>). Where it does not (a worker) the sessions and the draws follow
/// the published table with that process's own draw stream, so a worker never decides a lesson. A learner's preview
/// draws from the published table with a stream of its own (<c>Seeds.Spawn("preview")</c>) that training never reads.
/// In one process the scene draws from the owning driver itself, so a local run is unchanged.
/// <para>The table changes only at a version boundary (synced values), so every fragment is drawn under one known table,
/// and episodes carry its version back for the owner to count.</para>
/// </summary>
public sealed class SyncedCurriculum
{
    readonly SyncedValues _synced;
    ParamTable? _published;

    SyncedCurriculum(SyncedValues synced, SyncedKey<ParamTable> key, CurriculumDriver sessions, CurriculumDriver scene, bool decides)
    {
        _synced = synced;
        Key = key;
        Sessions = sessions;
        Scene = scene;
        Decides = decides;
    }

    /// <summary>
    /// The curriculum of a process with <paramref name="role"/>: <paramref name="own"/> makes the deciding driver
    /// (<c>CurriculumDriver.Own</c>) where training happens and is not called elsewhere. The deciding side publishes its
    /// first table at once.
    /// </summary>
    public static SyncedCurriculum Create(ProcessRole role, SyncedValues synced, SyncedKey<ParamTable> key, CurriculumSetup setup,
        Func<CurriculumSetup, CurriculumDriver> own)
    {
        ArgumentNullException.ThrowIfNull(synced);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(own);
        if (!ModulePlacement.Training.RunsIn(role))
        {
            var follower = Follower(synced, key, setup);
            return new SyncedCurriculum(synced, key, follower, follower, decides: false);
        }
        var owner = own(setup) ?? throw new InvalidOperationException("The curriculum's own driver was not made.");
        var scene = role == ProcessRole.Learner ? Follower(synced, key, setup with { Seeds = setup.Seeds.Spawn("preview") }) : owner;
        var curriculum = new SyncedCurriculum(synced, key, owner, scene, decides: true);
        curriculum.PublishChanges();
        return curriculum;
    }

    public SyncedKey<ParamTable> Key { get; }
    /// <summary>The driver the sessions train with (<c>SessionOptions.Curriculum</c>): the owner where training happens, else a follower.</summary>
    public CurriculumDriver Sessions { get; }
    /// <summary>The driver episodes draw from where the scene runs (the parameter provider's).</summary>
    public CurriculumDriver Scene { get; }
    /// <summary>True where training happens: this process decides the lesson and publishes it.</summary>
    public bool Decides { get; }

    /// <summary>
    /// Publishes the owner's table when it is not the one published last (a new lesson, a ramp's step, a pin, a resumed
    /// run); it reaches the scene side at the next boundary. Cheap when nothing changed. Does nothing where the lesson is
    /// followed.
    /// </summary>
    public void PublishChanges()
    {
        if (!Decides || Sessions.Table is not { } table || ReferenceEquals(table, _published)) return;
        _published = table;
        _synced.Publish(Key, table);
    }

    /// <summary>A callback that publishes after every update, lesson change and poll; one per session of the curriculum's behaviors.</summary>
    public TrainingCallback CreatePublisher() => new CurriculumPublisher(this);

    static CurriculumDriver Follower(SyncedValues synced, SyncedKey<ParamTable> key, CurriculumSetup setup) =>
        CurriculumDriver.Follow(() => synced.TryGet(key, out var table) ? table : null, setup);
}
