namespace GodotRL.Tools;

/// <summary>Whether a tool can work, and if not, the reason the user reads.</summary>
public sealed record Availability(string? Reason)
{
    public static readonly Availability Ready = new((string?)null);

    public bool IsReady => Reason is null;

    public static Availability No(string reason) => new(reason);
}
