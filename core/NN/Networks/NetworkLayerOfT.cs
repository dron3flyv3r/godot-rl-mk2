using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;

namespace GodotRL.NN.Networks;

/// <summary>A layer of one settings type: the base of every generated layer class (<c>Linear : NetworkLayer&lt;LinearSettings&gt;</c>).</summary>
public abstract class NetworkLayer<TSettings> : NetworkLayer where TSettings : LayerSettings
{
    protected NetworkLayer(TSettings settings, SourceLocation? source) : base(settings, source) { }

    public new TSettings Settings => (TSettings)base.Settings;
}
