namespace GodotRL.Data;

/// <summary>
/// Capability of an on-policy algorithm: the fewest steps each agent should give one update, from the algorithm's own
/// math (PPO: about three times its advantage look-ahead, from gamma and lambda; A2C: a short n-step piece). The shell
/// asks it when the floor is <see cref="StepFloorMode.Auto"/>; an algorithm without it has no floor.
/// </summary>
public interface IStepFloor
{
    int MinStepsPerAgent { get; }
}
