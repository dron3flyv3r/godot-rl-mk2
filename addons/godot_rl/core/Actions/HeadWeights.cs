using System;

namespace GodotRL.Actions;

/// <summary>
/// The weights that make one action's parameters: the linear layer behind its computed ones, laid out <c>[inputs, computed]</c>
/// with one bias each, and its learned ones (<see cref="HeadParameterSource"/>).
/// </summary>
public readonly ref struct HeadWeights(Span<float> weight, Span<float> bias, Span<float> learned)
{
    public Span<float> Weight { get; } = weight;
    public Span<float> Bias { get; } = bias;
    public Span<float> Learned { get; } = learned;
    public int Computed => Bias.Length;
    public int Inputs => Bias.Length == 0 ? 0 : Weight.Length / Bias.Length;

    /// <summary>The weights into computed parameter <paramref name="parameter"/> come from every input: this one's.</summary>
    public ref float From(int input, int parameter) => ref Weight[input * Computed + parameter];
}
