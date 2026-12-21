using GodotRL.Fields;

namespace GodotRL.Curriculum;

/// <summary>
/// One field's value in a resolved lesson: the distribution, where it comes from, and the lesson that set it
/// (<see cref="StageRef.None"/> for the base or the declared value). <see cref="Ramps"/>: a ramp that moves in this
/// lesson (it set it; a base ramp moves in the first lesson, or for the whole run without lessons).
/// </summary>
public readonly record struct LessonValue(FieldSlot Field, ParamDistribution Value, ValueOrigin Origin, StageRef From, bool Ramps);
