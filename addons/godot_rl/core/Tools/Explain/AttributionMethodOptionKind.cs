using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>A method that can explain an input of the tool's first model, of the inputs a <see cref="MethodFilterAttribute"/> on the option takes; the usual one for them first.</summary>
public sealed class AttributionMethodOptionKind : ChoiceOptionKind<AttributionMethod>
{
    public override string Id => "attribution_method";
    public override string Label => "Attribution method";

    protected override IEnumerable<AttributionMethod> Choices(ToolOptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var filter = context.Property.GetCustomAttribute<MethodFilterAttribute>(inherit: true);
        var inputs = (context.Inputs.OfType<ModelNetwork>().FirstOrDefault()?.Header.Observations.Inputs ?? []).Where(input => filter?.Takes(input) ?? true).ToArray();
        return Catalog<AttributionMethod>.All.Where(method => inputs.Any(method.Fits))
            .OrderBy(method => inputs.Where(method.Fits).Min(input => method.RankFor(input) ?? int.MaxValue));
    }

    protected override string KeyOf(AttributionMethod value) => value.Id;
    protected override string LabelOf(AttributionMethod value) => value.Label;
}
