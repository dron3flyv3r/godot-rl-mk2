using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>
/// A way to say what each observed value did for an action. A new method is one class: it is found, and offered wherever a tool has an
/// <see cref="AttributionMethod"/> option.
/// </summary>
public abstract class AttributionMethod : Descriptor
{
    /// <summary>Whether it can explain this input.</summary>
    public abstract bool Fits(ObservationKey input);

    /// <summary>Its place among the methods that fit the input, the lowest first; null comes last.</summary>
    public virtual int? RankFor(ObservationKey input) => null;

    /// <summary>
    /// One number for each value of the request's input: above 0 for what raised the output, below 0 for what lowered it, compared with the baseline. The numbers of a
    /// picture's pixel are those of its channels: add them up. As many as the request's <see cref="AttributionRequest.Range"/> counts, all finite.
    /// </summary>
    public abstract float[] Explain(AttributionRequest request);

    /// <summary>
    /// <see cref="Explain"/> for several inputs of one observation, in their order, each of which it fits. Override it when the method works them all out at once anyway.
    /// </summary>
    public virtual IReadOnlyList<float[]> ExplainEach(AttributionRequest request, IReadOnlyList<ObservationKey> inputs)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(inputs);
        return [.. inputs.Select(input => Explain(request.For(input)))];
    }

    /// <summary>For a page of pictures: what a bright spot says about <paramref name="action"/> (the action's name), as one short sentence.</summary>
    public virtual string AboutBrightSpots(string action) => $"The brighter a spot, the more {action} changed because of it.";
}
