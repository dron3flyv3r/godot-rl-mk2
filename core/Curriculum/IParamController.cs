using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>The researcher hook: owns the current table and decides when it changes.</summary>
public interface IParamController : IStateful
{
    ParamTable Current { get; }
    /// <summary>True when <see cref="Current"/> changed.</summary>
    bool OnUpdate(CurriculumContext ctx);
    /// <summary>Where the current lesson's goal stands after the last update; null for a controller without lessons.</summary>
    GoalProgress? GoalProgress => null;
}
