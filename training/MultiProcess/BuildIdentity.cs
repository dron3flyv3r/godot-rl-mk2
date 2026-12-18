using System.Globalization;
using GodotRL.Distributed.Wire;

namespace GodotRL.Training.MultiProcess;

/// <summary>
/// The first parts of the build id learner and workers must share: the protocol, the plugin version and the game assembly
/// (which holds the plugin, so a rebuilt game is another build). The hash of the scene's behavior signatures is checked
/// when a worker sends its <c>Spec</c>.
/// </summary>
public static class BuildIdentity
{
    public static string Current { get; } = string.Create(CultureInfo.InvariantCulture,
        $"p{WireProtocol.Version}/v{GodotRLInfo.Version}/{typeof(BuildIdentity).Module.ModuleVersionId:N}");
}
