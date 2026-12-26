using System.Text.Json;
using GodotRL.Config;

namespace GodotRL.Tools;

public sealed class FloatOptionKind : NumberOptionKind<float>
{
    public override string Id => "float";
    public override string Label => "Number";
    public override JsonElement Write(float value) => OptionJson.Of(value);
    protected override bool TryParse(JsonElement json, out float value) => SettingJson.TryRead(json, out value);
}
