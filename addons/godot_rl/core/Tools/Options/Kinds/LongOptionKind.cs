using System.Text.Json;
using GodotRL.Config;

namespace GodotRL.Tools;

public sealed class LongOptionKind : NumberOptionKind<long>
{
    public override string Id => "long";
    public override string Label => "Large whole number";
    public override JsonElement Write(long value) => OptionJson.Of(value);
    protected override bool TryParse(JsonElement json, out long value) => SettingJson.TryRead(json, out value);
}
