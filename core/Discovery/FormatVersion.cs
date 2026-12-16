namespace GodotRL.Discovery;

/// <summary>Model format versions. A model's required version is the largest <c>Since</c> of what it uses.</summary>
public static class FormatVersion
{
    /// <summary>The newest .rlmodel version this build reads and writes.</summary>
    [GdCatalogConstant("MODEL_FORMAT")]
    public const int NewestReadable = 5;
}
