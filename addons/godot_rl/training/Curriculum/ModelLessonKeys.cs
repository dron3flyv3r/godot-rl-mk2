using GodotRL.Discovery;

namespace GodotRL;

/// <summary>
/// The header metadata keys that tell which curriculum lesson a model was saved in. The editor's
/// <c>model_lesson.gd</c> reads the same keys.
/// </summary>
[GdMirror("res://addons/godot_rl/editor/common/model_lesson.gd", Member = "RLKeys")]
public static class ModelLessonKeys
{
    public const string Lesson = RLCurriculumLearning.LessonKey, LessonName = RLCurriculumLearning.LessonNameKey,
        LessonCount = RLCurriculumLearning.LessonCountKey;
}
