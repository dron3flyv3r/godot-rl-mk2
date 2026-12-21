namespace GodotRL.Curriculum;

/// <summary>
/// What an agent's episode drew, besides the values: the stage, the table version, the table's label and
/// whether this is a revisit of an earlier stage. Crosses to GDScript under <c>RLContract.ParamDraw</c> keys.
/// </summary>
public readonly record struct ParamDraw(StageRef Stage, TableVersion Version, string Label, bool Revisit)
{
    public static ParamDraw None => new(StageRef.None, TableVersion.None, "", false);
}
