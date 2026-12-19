using System.Globalization;
using Godot;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>
/// Evaluation: a child of <c>RLAcademy</c> that, after every <see cref="Every"/> updates, plays <see cref="Episodes"/>
/// episodes with that update's weights, frozen and deterministic, recording nothing. Their mean reward becomes the
/// training's progress (what keeps <c>best.rlmodel</c>, and what progress goals and stop conditions read) in place of the
/// mean reward of training episodes, which mixes in exploration. Without this node progress comes from training episodes.
/// <para>The episodes are played where the scene runs: in one process by its own agents, and with <c>RLMultiProcess</c>
/// split over the workers by worker id, at the version boundary, which delays that round. Agents are not reset when an
/// evaluation begins: only episodes that start under it are counted. The learner's preview never plays them.</para>
/// </summary>
[GlobalClass]
public partial class RLEvaluation : RLAcademyModule
{
    public static readonly DiagnosticCode BadValue = new("evaluation.bad_value", Severity.Error,
        "An RLEvaluation node has a setting that cannot be used (updates between evaluations or episodes below 1).",
        "Set Every and Episodes on the RLEvaluation node to 1 or more.");

    /// <summary>Updates between two evaluations.</summary>
    [Export(PropertyHint.Range, "1,1000,1,or_greater,suffix:updates")]
    public int Every { get; set; } = 10;

    /// <summary>Episodes per evaluation, over all the processes that play them.</summary>
    [Export(PropertyHint.Range, "1,1000,1,or_greater,suffix:episodes")]
    public int Episodes { get; set; } = 10;

    protected internal override void ConfigureRun(RunSetup setup)
    {
        if (Every < 1 || Episodes < 1)
        {
            setup.Diagnostics.Error(BadValue, Name,
                string.Create(CultureInfo.InvariantCulture, $"{Name} evaluates every {Every} updates with {Episodes} episodes; set both to 1 or more."));
            return;
        }
        setup.Evaluation = new EvaluationPlan(Every, Episodes);
    }
}
