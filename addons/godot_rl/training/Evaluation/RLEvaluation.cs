using System.Globalization;
using Godot;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Evaluation;

namespace GodotRL;

/// <summary>
/// Tests the policy during training: a child of <c>RLAcademy</c> that, after every <see cref="Every"/> updates, plays
/// <see cref="Episodes"/> episodes without trying random actions, and uses their mean reward to judge progress.
/// <para>The episodes run with that update's weights, frozen and deterministic, recording nothing. Their mean reward becomes the
/// training's progress (what keeps <c>best.rlmodel</c>, and what progress goals and stop conditions read) in place of the
/// mean reward of training episodes, which mixes in exploration. Without this node progress comes from training episodes.</para>
/// <para>The episodes are played where the scene runs: in one process by its own agents, and with <c>RLMultiProcess</c>
/// split over the workers by worker id, at the version boundary, which delays that round. Agents are not reset when an
/// evaluation begins: only episodes that start under it are counted. The learner's preview never plays them.</para>
/// <para>Evaluation waits for its episodes to end, so a scene whose agents can play forever stalls it. <see cref="MaxEpisodeSteps"/>
/// and <see cref="TimeLimit"/> bound it: an episode a cap cuts off counts as truncated, with the reward it had, and the
/// training log says once that a cap was hit.</para>
/// </summary>
[GlobalClass]
public partial class RLEvaluation : RLAcademyModule
{
    public static readonly DiagnosticCode BadValue = new("evaluation.bad_value", Severity.Error,
        "An RLEvaluation node has a setting that cannot be used (updates between evaluations or episodes below 1, or a negative cap).",
        "Set Every and Episodes on the RLEvaluation node to 1 or more, and the cap to 0 or more.");

    /// <summary>How many policy updates lie between two evaluations.</summary>
    [Export(PropertyHint.Range, "1,1000,1,or_greater,suffix:updates")]
    public int Every { get; set; } = 10;

    /// <summary>How many episodes each evaluation plays, counted over all processes.</summary>
    [Export(PropertyHint.Range, "1,1000,1,or_greater,suffix:episodes")]
    public int Episodes { get; set; } = 10;

    /// <summary>
    /// The most decisions an evaluation episode may take before it is cut off. 0: no cap. Set it when an agent can play
    /// forever, or the evaluation never finishes.
    /// <para>The evaluation ends the episode in the game, as the agent's own Max Decisions would: one the evaluation began counts as truncated, with the reward it earned so far; one that began before it
    /// counts nowhere.</para>
    /// </summary>
    [Export(PropertyHint.Range, "0,1000000,1,or_greater,suffix:steps")]
    public int MaxEpisodeSteps { get; set; }

    /// <summary>
    /// The most seconds of real time an evaluation may take. 0: no limit. A limit makes the result depend on the
    /// machine's speed, so the run does not repeat exactly.
    /// <para>The time is per process. When it has passed, the episodes it left
    /// open count as truncated, as far as they got, and what it played is reported; they are not interrupted in the game
    /// and play on as training episodes.
    /// It is checked at the process's decisions, so a scene that is paused plays on once it runs again.</para>
    /// </summary>
    [Export(PropertyHint.Range, "0,3600,1,or_greater,suffix:s")]
    public float TimeLimit { get; set; }

    protected internal override void ConfigureRun(RunSetup setup)
    {
        if (Every < 1 || Episodes < 1 || MaxEpisodeSteps < 0 || TimeLimit < 0f)
        {
            setup.Diagnostics.Error(BadValue, Name,
                string.Create(CultureInfo.InvariantCulture, $"{Name} evaluates every {Every} updates with {Episodes} episodes, cap {MaxEpisodeSteps} steps and {TimeLimit} s; set the first two to 1 or more and the cap to 0 or more."));
            return;
        }
        setup.Evaluation = new EvaluationPlan(Every, Episodes) { Cap = new EvaluationCap(MaxEpisodeSteps, TimeLimit) };
    }
}
