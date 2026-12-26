namespace GodotRL.Tools;

/// <summary>What a tool shows. Immutable; put together from the records in this folder or an own one with an own view.</summary>
public abstract record Result
{
    public static Column Column(params Result[] items) => new(items);
    public static Row Row(params Result[] items) => new(items);
}
