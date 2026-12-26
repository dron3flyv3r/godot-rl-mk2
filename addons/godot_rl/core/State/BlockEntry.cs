namespace GodotRL.State;

/// <summary>One saved value: <paramref name="Count"/> elements, <paramref name="Offset"/> bytes after the first block's start.</summary>
internal readonly record struct BlockEntry(string Path, BlockType Type, int Count, long Offset)
{
    public int Length => Count * StateBlob.ElementSize(Type);
}
