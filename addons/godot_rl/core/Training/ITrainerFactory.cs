namespace GodotRL.Training;

/// <summary>Builds a trainer. <see cref="Config.AlgorithmConfig"/> implements it.</summary>
public interface ITrainerFactory
{
    ITrainer Create(TrainerContext context);
}
