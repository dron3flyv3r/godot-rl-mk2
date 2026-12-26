using System;
using System.Text.Json;

namespace GodotRL.Tools;

public sealed class OutputFolderOptionKind : ToolOptionKind<OutputFolder>
{
    public override string Id => "output_folder";
    public override string Label => "Output folder";
    public override ToolOptionControl Control => ToolOptionControl.Folder;

    public override JsonElement Write(OutputFolder value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return OptionJson.Of(value.Path);
    }

    public override bool TryRead(JsonElement json, ToolOptionContext context, out OutputFolder? value)
    {
        value = json.ValueKind == JsonValueKind.String && json.GetString() is { } path && !string.IsNullOrWhiteSpace(path) ? new OutputFolder(path) : null;
        return value is not null;
    }
}
