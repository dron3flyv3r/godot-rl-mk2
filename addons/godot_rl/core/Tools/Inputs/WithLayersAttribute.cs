using System;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>
/// On a <see cref="ModelNetwork"/> input: offers only models with a layer made by one of these <c>[Layer]</c> classes. <paramref name="reason"/> is
/// what the user reads when there is none.
/// </summary>
public sealed class WithLayersAttribute(string reason, params Type[] layers) : InputFilterAttribute
{
    public Type[] Layers { get; } = layers;
    public override string Reason { get; } = reason;

    public override bool Takes(ToolCandidate candidate, ToolSubject subject) =>
        SubjectModels.HeaderOf(ModelNetworkInput.PathOf(candidate, subject)) is not { } header
        || header.Graph.Nodes.Any(node => Layers.Contains(LayerRefOptionKind.ClassOf(node.Layer)));
}
