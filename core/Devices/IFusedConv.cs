using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>
/// A device with native convolution and max-pool kernels, forward and backward. Without it a convolution runs as its
/// composite: the windows gathered as rows (<c>TakeRows</c>), one matrix product, and a max over each window.
/// Every tensor here is batch-first and channels-last; the results are new, unrecorded tensors on the device.
/// </summary>
public interface IFusedConv
{
    /// <summary><c>x [B, H, W, C]</c>, weight <c>[kh, kw, C, F]</c>, bias <c>[F]</c> or null → <c>[B, OH, OW, F]</c>.</summary>
    Tensor Conv2D(Tensor x, Tensor weight, Tensor? bias, ConvGeometry geometry);

    /// <summary>The input's gradient <c>[B, H, W, C]</c> from the output's <c>[B, OH, OW, F]</c>.</summary>
    Tensor Conv2DInputGrad(Tensor grad, Tensor weight, ConvGeometry geometry);

    /// <summary>The weight's gradient <c>[kh, kw, C, F]</c> from the input and the output's gradient.</summary>
    Tensor Conv2DWeightGrad(Tensor x, Tensor grad, ConvGeometry geometry);

    /// <summary>
    /// <c>[B, OH, OW, C]</c> maxima of <c>x [B, H, W, C]</c>, and each maximum's window position <c>ky · kw + kx</c>
    /// (ties go to the first) for <see cref="MaxPool2DGrad"/>.
    /// </summary>
    (Tensor Output, Tensor Positions) MaxPool2D(Tensor x, ConvGeometry geometry);

    /// <summary>The input's gradient <c>[B, H, W, C]</c>: each output gradient added to the cell its maximum came from.</summary>
    Tensor MaxPool2DGrad(Tensor grad, Tensor positions, ConvGeometry geometry);
}
