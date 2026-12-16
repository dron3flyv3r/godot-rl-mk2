namespace GodotRL.Curriculum;

/// <summary>The built-in parameter distribution kinds, found by the catalog through these fields.</summary>
public static class ParamDistributionKinds
{
    public static readonly ParamDistributionKind Constant = new ConstantParamKind();
    public static readonly ParamDistributionKind Range = new RangeParamKind();
    public static readonly ParamDistributionKind Choice = new ChoiceParamKind();
    public static readonly ParamDistributionKind Ramp = new RampParamKind();
}
