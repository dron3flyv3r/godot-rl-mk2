using System.Text.Json;
using GodotRL.Config;

namespace GodotRL.Tools;

public sealed class DoubleOptionKind : NumberOptionKind<double>
{
    public override string Id => "double";
    public override string Label => "Precise number";
    public override JsonElement Write(double value) => OptionJson.Of(value);
    protected override bool TryParse(JsonElement json, out double value) => SettingJson.TryRead(json, out value);
}
