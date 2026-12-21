namespace GodotRL.Curriculum;

/// <summary>Where a lesson's value of a field comes from.</summary>
public enum ValueOrigin
{
    /// <summary>Nothing sets it: the parameter class's declared value.</summary>
    Declared,
    /// <summary>The plan's base.</summary>
    Base,
    /// <summary>The lesson itself.</summary>
    OwnLesson,
    /// <summary>An earlier lesson (<see cref="LessonValue.From"/>).</summary>
    EarlierLesson,
}
