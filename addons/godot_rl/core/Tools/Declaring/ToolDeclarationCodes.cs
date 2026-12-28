using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>What is wrong with a tool's class. The tool is left out until it is fixed; the other tools still work.</summary>
public static class ToolDeclarationCodes
{
    public static readonly DiagnosticCode NotATool = new("tool.not_a_tool", Severity.Error,
        "[RLTool] is on a class that cannot be a tool.",
        "Put [RLTool] on a non-abstract, non-generic class that derives from RLTool.");
    public static readonly DiagnosticCode NoConstructor = new("tool.no_constructor", Severity.Error,
        "A tool has no public constructor without parameters, so the Tools tab cannot create it.",
        "Remove the constructor's parameters: what a tool needs is an [Input] or [Option] property.");
    public static readonly DiagnosticCode BadProperty = new("tool.bad_property", Severity.Error,
        "A tool's [Input] or [Option] property cannot be set by the Tools tab.",
        "Make it a public property with a setter: { get; init; } for an [Input], { get; set; } for an [Option].");
    public static readonly DiagnosticCode NoInputKind = new("tool.no_input_kind", Severity.Error,
        "A tool has an [Input] of a type the Tools tab cannot load.",
        "Use a type that has an input kind (ModelNetwork, TrainingRun, or an IReadOnlyList of one for several), or write a public ToolInputKind for your type.");
    public static readonly DiagnosticCode BadStart = new("tool.bad_start", Severity.Error,
        "A tool has an [Input] with a StartsWith that it cannot have.",
        "Use StartsWith only on an IReadOnlyList of inputs, with 1 or more, or leave it out to start with all of them (in the tool's code).");
    public static readonly DiagnosticCode NoOptionKind = new("tool.no_option_kind", Severity.Error,
        "A tool has an [Option] of a type the Tools tab cannot show.",
        "Use a number, bool, enum, text or another type that has an option kind, or write a public ToolOptionKind for your type.");
    public static readonly DiagnosticCode NoControl = new("tool.no_control", Severity.Warning,
        "A tool has an [Option] whose type has no control, so its page does not show it.",
        "Mark it [Option(Hidden = true)] and edit it from the tool's own view.");
    public static readonly DiagnosticCode NoButtons = new("tool.no_buttons", Severity.Warning,
        "A tool asks for buttons for an [Option] that is not a choice, so its page shows the normal control.",
        "Use Look = OptionLook.Buttons on an enum, a LayerRef or another option with a list of choices, or remove it (in the tool's code).");
    public static readonly DiagnosticCode BadLimits = new("tool.bad_limits", Severity.Error,
        "A tool has an [Option] whose Min is above its Max, so no value fits.",
        "Set Min to the smallest and Max to the largest value the option takes (in the tool's code).");
    public static readonly DiagnosticCode BadDefault = new("tool.bad_default", Severity.Warning,
        "The value a tool's class gives an [Option] is not one the option takes, so it is not used.",
        "Give the property a first value that fits, such as '{ get; set; } = 10;' inside its Min and Max (in the tool's code). Until then, set the option on the tool's page.");
    public static readonly DiagnosticCode BadAction = new("tool.bad_action", Severity.Error,
        "A [ToolAction] method cannot be a button of the tool.",
        "Write it as 'public Task Name(ToolRun run)', with a name no other action of the tool has.");
    public static readonly DiagnosticCode BadGroup = new("tool.bad_group", Severity.Error,
        "A tool's Group is not a group of the toolbox.",
        "Use Inspect, Explain, Compare, Export or a public class of your own that derives from ToolGroup, or leave Group out.");
}
