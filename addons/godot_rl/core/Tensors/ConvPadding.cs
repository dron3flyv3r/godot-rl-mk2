namespace GodotRL.Tensors;

/// <summary>How a convolution treats the borders (TensorFlow's convention). Written in files as <c>valid</c> and <c>same</c>.</summary>
public enum ConvPadding : byte
{
    /// <summary>No padding: <c>out = floor((in − k) / s) + 1</c>.</summary>
    Valid,
    /// <summary>Zero padding so that <c>out = ceil(in / s)</c>; the extra cell of an odd total goes after.</summary>
    Same,
}
