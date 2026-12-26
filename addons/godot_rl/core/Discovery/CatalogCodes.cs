using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

public static class CatalogCodes
{
    public static readonly DiagnosticCode BadId = new("catalog.bad_id", Severity.Error,
        "A descriptor's id is not valid; outside the plugin it needs a dotted owner ('lab.my_layer').",
        "Give it a lowercase snake_case id, with an owner prefix outside the plugin (in code that extends GodotRL).");
    public static readonly DiagnosticCode DuplicateId = new("catalog.duplicate_id", Severity.Error,
        "Two descriptors have the same id; both are left out.",
        "Give each its own id (in code that extends GodotRL).");
    public static readonly DiagnosticCode CreateFailed = new("catalog.create_failed", Severity.Error,
        "A descriptor could not be created; the message holds the error.",
        "Fix the error in the descriptor's constructor or field (in code that extends GodotRL).");
    public static readonly DiagnosticCode BadDeclaration = new("catalog.bad_declaration", Severity.Error,
        "A [Layer] or [Op] attribute sits on a class that cannot be one.",
        "Put [Layer] on a non-abstract LayerModule or RecurrentLayerModule with a (settings, ShapeList inputs) constructor, and [Op] on a non-abstract class (in code that extends GodotRL).");
    public static readonly DiagnosticCode NotPublic = new("catalog.not_public", Severity.Error,
        "A class declares something for GodotRL (a tool, an input or option kind, a group, a layer) but is not public, so it is left out.",
        "Write 'public' before the class, and before the class it is nested in (in code that extends GodotRL).");
    public static readonly DiagnosticCode NoEditorDefault = new("catalog.no_editor_default", Severity.Warning,
        "A layer type has no default for the editor.",
        "Give the layer type an editor default (in code that extends GodotRL).");
    public static readonly DiagnosticCode UnknownId = new("catalog.unknown_id", Severity.Error,
        "A file or setting names a kind (layer, head, value kind…) that is not in this build.",
        "Use a kind that exists; one from an extension needs that extension installed.");
}
