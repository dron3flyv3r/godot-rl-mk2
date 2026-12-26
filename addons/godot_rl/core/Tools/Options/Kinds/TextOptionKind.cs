using System.Text.Json;

namespace GodotRL.Tools;

public sealed class TextOptionKind : ToolOptionKind<string>
{
    public override string Id => "text";
    public override string Label => "Text";
    public override ToolOptionControl Control => ToolOptionControl.Text;
    public override JsonElement Write(string value) => OptionJson.Of(value);

    public override bool TryRead(JsonElement json, ToolOptionContext context, out string? value)
    {
        value = json.ValueKind == JsonValueKind.String ? json.GetString() : null;
        return value is not null;
    }
}
