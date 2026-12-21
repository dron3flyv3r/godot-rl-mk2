using GodotRL.NN.Graphs;

namespace GodotRL;

/// <summary>How the editor says which heads share a body.</summary>
internal static class SharingText
{
    public static string Of(Sharing sharing) => sharing switch
    {
        Sharing.Shared => "actor and critic share one body",
        Sharing.PerHead => "a body per critic head",
        _ => "actor and critic apart",
    };
}
