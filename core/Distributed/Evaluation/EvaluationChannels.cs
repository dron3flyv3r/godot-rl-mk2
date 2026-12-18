namespace GodotRL.Distributed.Evaluation;

/// <summary>The module channels evaluation travels on: requests from the learner, reports from the scene side.</summary>
public static class EvaluationChannels
{
    public static readonly ModuleChannel Requests = new("evaluation/request");
    public static readonly ModuleChannel Reports = new("evaluation/report");
}
