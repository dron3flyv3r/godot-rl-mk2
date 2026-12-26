namespace GodotRL.Training.Session;

/// <summary>A kind the run keeps in one file.</summary>
public abstract class SingleFileModelKind : RunModelKind
{
    protected abstract string FileName { get; }

    public sealed override (string Label, int Place)? Describe(string fileName) => fileName == FileName ? (Label, 0) : null;
}

public sealed class BestModelKind : SingleFileModelKind
{
    public override string Id => "best";
    public override string Label => "Best model";
    public override int Order => 0;
    protected override string FileName => RunFolder.Best;
}

public sealed class LatestModelKind : SingleFileModelKind
{
    public override string Id => "latest";
    public override string Label => "Latest model";
    public override int Order => 10;
    protected override string FileName => RunFolder.Model;
}
