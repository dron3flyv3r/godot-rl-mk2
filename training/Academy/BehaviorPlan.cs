using System.Collections.Generic;
using GodotRL.Bridge;

namespace GodotRL.Academy;

/// <summary>The training agents of one behavior: what one session is built for.</summary>
internal sealed record BehaviorPlan(BehaviorRef Behavior, string Name, List<IAgent> Agents);
