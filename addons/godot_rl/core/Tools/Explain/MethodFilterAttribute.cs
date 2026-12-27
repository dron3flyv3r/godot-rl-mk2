using System;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>On an <see cref="AttributionMethod"/> option: offers only methods that can explain inputs of one sort, and none when the model has no such input.</summary>
[AttributeUsage(AttributeTargets.Property)]
public abstract class MethodFilterAttribute : Attribute
{
    public abstract bool Takes(ObservationKey input);
}

/// <summary>Methods for the model's pictures.</summary>
public sealed class ForPicturesAttribute : MethodFilterAttribute
{
    public override bool Takes(ObservationKey input) => ObservationKinds.IsPicture(input);
}

/// <summary>Methods for the model's numbers.</summary>
public sealed class ForNumbersAttribute : MethodFilterAttribute
{
    public override bool Takes(ObservationKey input) => !ObservationKinds.IsPicture(input);
}
