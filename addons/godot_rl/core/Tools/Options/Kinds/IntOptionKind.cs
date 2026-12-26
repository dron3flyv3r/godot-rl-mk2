using System.Text.Json;
using GodotRL.Config;

namespace GodotRL.Tools;

public sealed class IntOptionKind : NumberOptionKind<int>
{
    public override string Id => "int";
    public override string Label => "Whole number";
    public override JsonElement Write(int value) => OptionJson.Of(value);
    protected override bool TryParse(JsonElement json, out int value) => SettingJson.TryRead(json, out value);
}
