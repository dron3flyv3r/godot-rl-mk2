using GodotRL.Data;

namespace GodotRL.Training;

/// <summary>Picks actions for a decision batch: reads observation and mask rows, writes action rows.</summary>
public interface IDecider
{
    void Decide(DecisionBatch batch);
}
