using System.Text.Json;
using GodotRL.Config;

namespace GodotRL.Tools;

public sealed class BoolOptionKind : ToolOptionKind<bool>
{
    public override string Id => "bool";
    public override string Label => "On or off";
    public override ToolOptionControl Control => ToolOptionControl.Toggle;
    public override JsonElement Write(bool value) => OptionJson.Of(value);
    public override bool TryRead(JsonElement json, ToolOptionContext context, out bool value) => SettingJson.TryRead(json, out value);
}
