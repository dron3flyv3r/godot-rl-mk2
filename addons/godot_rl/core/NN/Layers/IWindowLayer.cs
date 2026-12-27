using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>A layer module whose output cells each read one window of a <c>[height, width, channels]</c> grid: a convolution or a pool.</summary>
public interface IWindowLayer
{
    ConvGeometry Geometry { get; }
}
