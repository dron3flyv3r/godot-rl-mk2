namespace GodotRL.Tools.BuiltIn;

/// <summary>What the two sides of an attribution mean for one output.</summary>
static class ForAndAgainst
{
    public static SideTitles Of(ExplainedOutput output) =>
        output.IsChoice ? new("against", "for") : output.Size == 1 ? new("lower", "higher") : new("smaller change", "larger change");
}
