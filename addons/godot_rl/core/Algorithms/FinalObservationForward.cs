using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.Policies;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>The policy over the final observations of truncated steps: one forward without gradient, on first use.</summary>
internal sealed class FinalObservationForward(PolicyModel policy)
{
    Tensor? _observations;
    Tensor? _state;
    PolicyOutput? _output;

    public void Reset(Tensor observations, Tensor? state)
    {
        _observations = observations;
        _state = state;
        _output = null;
    }

    public Tensor Evaluate(Head head)
    {
        if (_output is null)
            using (Autograd.NoGrad())
                _output = policy.Forward(new PolicyInput(_observations!, State: _state), ForwardContext.Acting);
        return _output[head];
    }
}
