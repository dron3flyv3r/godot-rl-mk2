using System;
using Godot;
using GodotRL.Training;
using GodotRL.Training.Stopping;

namespace GodotRL.Stopping;

/// <summary>
/// A stop condition answered by a GDScript <c>RLStopRule</c>: each check fills one <c>RLTrainingProgress</c> and asks
/// the rule's <c>_stop_reason</c>. A rule that answers with anything but a String (a script error answers nothing)
/// throws, so the run ends failed and names the rule.
/// </summary>
internal sealed class RuleCondition : StopCondition
{
    readonly Resource _rule;
    readonly GodotObject _progress;

    public RuleCondition(Resource rule)
    {
        _rule = rule;
        _progress = GD.Load<GDScript>(StopRuleContract.ProgressScript).New().AsGodotObject();
        Name = NameOf(rule);
    }

    public override string Name { get; }

    public override string? Check(TrainingContext ctx)
    {
        Fill(ctx);
        var answer = _rule.Call(StopRuleContract.StopReason, _progress);
        if (answer.VariantType is not (Variant.Type.String or Variant.Type.StringName))
            throw new InvalidOperationException($"{Name}.{StopRuleContract.StopReason} answered {answer.VariantType}, not a String (a script error answers nothing).");
        string reason = answer.AsString();
        return reason.Length > 0 ? reason : null;
    }

    void Fill(TrainingContext ctx)
    {
        var clock = ctx.Clock;
        var last = ctx.LastProgress;
        _progress.Set(StopRuleContract.Behavior, ctx.Behavior);
        _progress.Set(StopRuleContract.Steps, clock.Steps);
        _progress.Set(StopRuleContract.TotalSteps, clock.TotalSteps ?? 0);
        _progress.Set(StopRuleContract.Updates, clock.Updates);
        _progress.Set(StopRuleContract.ElapsedSeconds, ctx.Elapsed.TotalSeconds);
        _progress.Set(StopRuleContract.HasReward, last.HasValue);
        _progress.Set(StopRuleContract.Reward, last?.Reward ?? 0f);
        _progress.Set(StopRuleContract.BestReward, ctx.BestProgress?.Reward ?? 0f);
        _progress.Set(StopRuleContract.FromEvaluation, last?.FromEvaluation ?? false);
        _progress.Set(StopRuleContract.Episodes, ctx.Episodes.Count);
        _progress.Set(StopRuleContract.SuccessRate, ctx.Episodes.Rate(EpisodeResult.Success));
        _progress.Set(StopRuleContract.Lesson, ctx.Stage.Index);
        _progress.Set(StopRuleContract.LessonCount, ctx.StageCount);
        _progress.Set(StopRuleContract.InFinalLesson, ctx.IsInFinalStage(ctx.Stage));
        _progress.Set(StopRuleContract.Preflight, ctx.IsPreflight);
    }

    /// <summary>The rule script's class name, else its file name.</summary>
    static string NameOf(Resource rule)
    {
        if (rule.GetScript().AsGodotObject() is not Script script) return rule.GetClass();
        string global = script.GetGlobalName();
        return global.Length > 0 ? global : script.ResourcePath.GetFile().GetBaseName();
    }

    /// <summary>True when <paramref name="rule"/>'s script is <c>RLStopRule</c> or extends it.</summary>
    public static bool IsRule(Resource? rule)
    {
        for (var script = rule?.GetScript().AsGodotObject() as Script; script is not null; script = script.GetBaseScript())
            if (script.ResourcePath == StopRuleContract.RuleScript) return true;
        return false;
    }
}
