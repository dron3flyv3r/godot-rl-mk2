using GodotRL.Config;
using GodotRL.Data;

namespace GodotRL.Algorithms;

/// <summary>
/// The settings every on-policy algorithm shares (PPO, A2C): the steps an update collects over all agents, and the
/// per-agent step floor that may raise it. The trainer gives the floor to the store
/// (<see cref="StoreSpec.MinStepsPerAgent"/>), asking the algorithm (<see cref="IStepFloor"/>) when it is
/// <see cref="StepFloorMode.Auto"/>. Derive an outside on-policy algorithm's config from it to get both.
/// </summary>
public abstract record OnPolicyConfig : AlgorithmConfig
{
    [Hyper(Group = "Rollout", Min = 1, SoftMax = 65536, Summary = true,
        Help = "Environment steps collected per update, over all agents. With many agents an update may use more: see Step Floor.")]
    public int StepsPerUpdate { get; init; } = 2048;

    [Hyper(Group = "Rollout",
        Help = "The fewest steps each agent gives an update. Auto: the algorithm's own (PPO from Gamma and Lambda, A2C 5). Off: Steps per update only. Fixed: Min Steps Per Agent.")]
    public StepFloorMode StepFloor { get; init; } = StepFloorMode.Auto;

    [ShownWhen(nameof(StepFloor), StepFloorMode.Fixed)]
    [Hyper(Group = "Rollout", Min = 1, SoftMax = 256, Help = "The fewest steps each agent gives an update when Step Floor is Fixed.")]
    public int MinStepsPerAgent { get; init; } = 64;

    /// <summary><see cref="StepFloor"/> and <see cref="MinStepsPerAgent"/> as one value; setting it sets them.</summary>
    [CodeOnly]
    public Data.StepFloor Floor
    {
        get => Data.StepFloor.Of(StepFloor, MinStepsPerAgent);
        init
        {
            StepFloor = value.Mode;
            if (value.Mode == StepFloorMode.Fixed) MinStepsPerAgent = value.Steps;
        }
    }
}
