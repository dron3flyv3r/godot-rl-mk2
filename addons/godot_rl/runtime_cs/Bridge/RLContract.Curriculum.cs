using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>
    /// The plain description an <c>RLCurriculum</c> resource gives C# (<c>_rl_curriculum_data()</c>): its parameter
    /// fields, their declared values as one flat row, the base and the lessons (each value a distribution kind id and
    /// the arguments that kind reads), the revisit share and whether completed lessons save a model. Discrete fields
    /// carry choice indices, as everywhere flat values travel.
    /// </summary>
    [GdMirror(Script, Member = "")]
    public static class CurriculumData
    {
        public const string Script = "res://addons/godot_rl/training/Curriculum/curriculum_contract.gd";

        public static readonly StringName Method = "_rl_curriculum_data";
        public static readonly StringName Fields = "fields", Declared = "declared", Base = "base", Lessons = "lessons",
            RevisitShare = "revisit_share", SaveAtCompletion = "save_at_completion", Problems = "problems";

        /// <summary>One parameter field (an <c>RLField</c>).</summary>
        [GdMirror(CurriculumData.Script, Member = "RLFieldKeys")]
        public static class FieldKeys
        {
            public static readonly StringName Name = "name", Label = "label", Kind = "kind", Discrete = "discrete",
                Choices = "choices", Low = "low", High = "high", Size = "size", Labels = "labels", ChoiceValues = "choice_values";
        }

        /// <summary>The base or one lesson.</summary>
        [GdMirror(CurriculumData.Script, Member = "RLLessonKeys")]
        public static class LessonKeys
        {
            public static readonly StringName Name = "name", Values = "values", Goal = "goal";
        }

        /// <summary>One value of a lesson: the field, the distribution kind id, and that kind's arguments by key.</summary>
        [GdMirror(CurriculumData.Script, Member = "RLValueKeys")]
        public static class ValueKeys
        {
            public static readonly StringName Field = "field", Kind = "kind", Args = "args";
        }

        /// <summary>A lesson's goal (<c>RLLessonGoal</c>); the metric is a metric name, empty for none.</summary>
        [GdMirror(CurriculumData.Script, Member = "RLGoalKeys")]
        public static class GoalKeys
        {
            public static readonly StringName Measure = "measure", Threshold = "threshold", Compare = "compare",
                Window = "window", MinSteps = "min_steps", Metric = "metric";
        }

        /// <summary>One problem the resource found while describing itself (an <c>RLDiagnostic</c>).</summary>
        [GdMirror(CurriculumData.Script, Member = "RLProblemKeys")]
        public static class ProblemKeys
        {
            public static readonly StringName Severity = "severity", Code = "code", Path = "path", Message = "message";
        }
    }
}
