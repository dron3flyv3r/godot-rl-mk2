using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

public static class CatalogCodes
{
    public static readonly DiagnosticCode BadId = new("catalog.bad_id");
    public static readonly DiagnosticCode DuplicateId = new("catalog.duplicate_id");
    public static readonly DiagnosticCode CreateFailed = new("catalog.create_failed");
    public static readonly DiagnosticCode BadDeclaration = new("catalog.bad_declaration");
    public static readonly DiagnosticCode NoEditorDefault = new("catalog.no_editor_default");
    public static readonly DiagnosticCode UnknownId = new("catalog.unknown_id");
}
