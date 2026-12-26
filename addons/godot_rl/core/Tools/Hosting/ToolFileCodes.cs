using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public static class ToolFileCodes
{
    public static readonly DiagnosticCode OutsideAction = new("tool_files.outside_action", Severity.Error,
        "A tool tried to write files while it was only computing what to show.",
        "Write files in a [ToolAction] method, not in Run or Prepare (in the tool's code).");
    public static readonly DiagnosticCode ForeignFiles = new("tool_files.foreign_files", Severity.Error,
        "The output folder holds files this tool did not write; replacing the folder would delete them.",
        "Choose an empty or new folder, or move those files somewhere else.");
    public static readonly DiagnosticCode BadFolder = new("tool_files.bad_folder", Severity.Error,
        "The output folder is not a folder on disk that files can be put in.",
        "Choose a normal folder that is not a file or the root of a drive.");
    public static readonly DiagnosticCode BadName = new("tool_files.bad_name", Severity.Error,
        "A tool named a file that would not be inside its output folder, or that uses a reserved name.",
        "Use a relative name without '..' or ':' (in the tool's code).");
    public static readonly DiagnosticCode NotFinished = new("tool_files.not_finished", Severity.Warning,
        "An action opened a folder to write to but never finished it, so nothing was written.",
        "Call Finish() on what run.Write gave, after the last file (in the tool's code).");
    public static readonly DiagnosticCode WriteFailed = new("tool_files.write_failed", Severity.Error,
        "The files could not be written; the folder is as it was before.",
        "Check that the disk has room and that you may write to the folder, and close programs that use its files.");
}
