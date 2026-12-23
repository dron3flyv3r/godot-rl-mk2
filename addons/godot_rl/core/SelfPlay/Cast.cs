using GodotRL.Distributed.Wire;

namespace GodotRL.SelfPlay;

/// <summary>Who can play a side.</summary>
public enum CastKind : byte
{
    /// <summary>The newest policy; it trains.</summary>
    Live = 0,
    /// <summary>A line-up saved earlier in this run; <see cref="Cast.Id"/> is its pool id.</summary>
    Saved = 1,
    /// <summary>An opponent the user listed; <see cref="Cast.Id"/> is its place in the list.</summary>
    Fixed = 2,
}

/// <summary>Who plays one side for a whole match.</summary>
public readonly record struct Cast(CastKind Kind, int Id)
{
    /// <summary>The <see cref="Id"/> of an opponent that no list names: a side of the scene that does not train.</summary>
    public const int Unlisted = -1;

    public static Cast Live => default;
    public static Cast Saved(int id) => new(CastKind.Saved, id);
    public static Cast Fixed(int index) => new(CastKind.Fixed, index);

    public bool IsLive => Kind == CastKind.Live;

    internal void Write(WireBuffer buffer)
    {
        buffer.WriteU8((byte)Kind);
        buffer.WriteI32(Id);
    }

    internal static Cast Read(ref WireReader reader) => new((CastKind)reader.ReadTag((byte)CastKind.Fixed, "cast"), reader.ReadI32());
}
