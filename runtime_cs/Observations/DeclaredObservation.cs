using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;

namespace GodotRL.Observations;

/// <summary>
/// What an agent declares it observes (the GDScript <c>RLObservationDeclaration</c>, read once): the spec, what could
/// not be declared (the sensors without a declare method and the scripts whose keys could not be read), and where each
/// key comes from (<see cref="Sources"/>, in the GDScript <c>ObservationSource</c> form: the editor's network view shows
/// it, and it is no part of the network).
/// </summary>
internal sealed record DeclaredObservation(ObservationSpec Spec, IReadOnlyList<string> UndeclaredSensors, IReadOnlyList<string> UnreadScripts,
    Godot.Collections.Array Sources)
{
    static GodotObject? _declarations;

    /// <summary>A declaration that is exactly <paramref name="spec"/>, with nothing left out.</summary>
    public static DeclaredObservation Exactly(ObservationSpec spec) => new(spec, [], [], []);

    /// <summary>The declaration of <paramref name="agent"/>, a node with <c>_rl_core()</c>, also in the editor.</summary>
    public static DeclaredObservation Of(Node agent)
    {
        _declarations ??= GD.Load<Script>(RLContract.Sensor.Declaration.Script);
        var declaration = _declarations.Call(RLContract.Sensor.Declaration.OfAgent, agent).AsGodotObject();
        var spec = declaration.Call(RLContract.Sensor.Declaration.ToSpec).AsGodotDictionary();
        return new DeclaredObservation(ObservationSpecDictionary.Read(spec),
            spec[RLContract.Sensor.Declaration.UndeclaredSensors].AsStringArray(),
            spec[RLContract.Sensor.Declaration.UnreadScripts].AsStringArray(),
            spec[RLContract.Sensor.Declaration.Sources].AsGodotArray());
    }
}
