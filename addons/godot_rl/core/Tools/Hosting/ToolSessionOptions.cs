using System;
using System.Collections.Generic;
using System.Text.Json;

namespace GodotRL.Tools;

public sealed record ToolSessionOptions
{
    public TimeSpan FollowInterval { get; init; } = TimeSpan.FromSeconds(3);
    /// <summary>Inputs and options as they were left, by property name; what no longer fits is dropped.</summary>
    public IReadOnlyDictionary<string, JsonElement> Saved { get; init; } = new Dictionary<string, JsonElement>();
    internal TimeProvider Clock { get; init; } = TimeProvider.System;
}
