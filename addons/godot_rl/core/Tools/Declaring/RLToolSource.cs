using System;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>Reads <c>[RLTool]</c> classes into tools. One with a mistake is reported, with everything wrong with it, and left out.</summary>
public sealed class RLToolSource : DescriptorSource<RLToolKind>
{
    readonly Lazy<ToolSchemaReader> _schemas;
    readonly Lazy<ToolGroups> _groups;

    public RLToolSource() : this(() => Catalog<ToolInputKind>.All, () => Catalog<ToolOptionKind>.All, () => Catalog<ToolGroup>.All) { }

    internal RLToolSource(Func<IReadOnlyList<ToolInputKind>> inputs, Func<IReadOnlyList<ToolOptionKind>> options, Func<IReadOnlyList<ToolGroup>> groups)
    {
        _schemas = new(() => new ToolSchemaReader(inputs(), options()));
        _groups = new(() => new ToolGroups(groups()));
    }

    public override Type Marker => typeof(RLToolAttribute);

    public override IEnumerable<RLToolKind> From(Type type, DiagnosticList problems)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(problems);
        if (type.GetCustomAttribute<RLToolAttribute>(inherit: false) is not { } attribute) yield break;
        var found = new DiagnosticList();
        var kind = Read(type, attribute, found.Under(type.FullName ?? type.Name));
        problems.AddRange(found);
        if (kind is not null && !found.HasErrors) yield return kind;
    }

    RLToolKind? Read(Type type, RLToolAttribute attribute, DiagnosticList problems)
    {
        if (!typeof(RLTool).IsAssignableFrom(type) || type.IsAbstract || type.IsGenericTypeDefinition)
        {
            problems.Error(ToolDeclarationCodes.NotATool, "", $"{type.Name} has [RLTool], but it is not a non-abstract, non-generic class that derives from RLTool.");
            return null;
        }
        if (type.GetConstructor(Type.EmptyTypes) is null)
            problems.Error(ToolDeclarationCodes.NoConstructor, "", $"{type.Name} needs a public constructor without parameters.");
        var group = _groups.Value.Of(attribute.Group, problems);
        var schema = _schemas.Value.Read(type, problems);
        return group is null ? null : new RLToolKind(type, attribute, group, schema);
    }
}
