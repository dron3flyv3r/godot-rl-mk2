namespace GodotRL.Curriculum;

/// <summary>A stage (lesson) of a parameter source. <see cref="None"/> when there is no curriculum.</summary>
public readonly record struct StageRef(int Index)
{
    public static readonly StageRef None = new(-1);
    public bool IsNone => Index < 0;
}
