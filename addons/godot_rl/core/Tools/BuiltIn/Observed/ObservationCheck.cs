using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools.BuiltIn;

/// <summary>
/// One thing that can be wrong with what an agent sees, shown by Observations. A new check is one public class that derives from <see cref="ObservationCheck{TObserved}"/>;
/// nothing lists them. Its <see cref="Descriptor.Label"/> stands in the table.
/// </summary>
public abstract class ObservationCheck : Descriptor
{
    private protected ObservationCheck() { }

    internal abstract ObservationLevel? LevelOf(Observed observed);
    internal abstract string Say(IReadOnlyList<Observed> found);
}

/// <typeparam name="TObserved"><see cref="ObservedNumber"/> or <see cref="ObservedPicture"/>.</typeparam>
public abstract class ObservationCheck<TObserved> : ObservationCheck where TObserved : Observed
{
    /// <summary>How bad it is for this one; null when there is nothing to say.</summary>
    public abstract ObservationLevel? Find(TObserved observed);

    /// <summary>What was found and what to do about it, in plain sentences.</summary>
    /// <param name="found">Values of one observation, at least one, all found at the same level.</param>
    public abstract string Describe(IReadOnlyList<TObserved> found);

    internal sealed override ObservationLevel? LevelOf(Observed observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        return observed is TObserved own ? Find(own) : null;
    }

    internal sealed override string Say(IReadOnlyList<Observed> found) => Describe([.. found.Cast<TObserved>()]);
}
