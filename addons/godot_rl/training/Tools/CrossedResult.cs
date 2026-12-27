using Godot.Collections;

namespace GodotRL.Tools;

/// <summary>
/// A result as the editor got it. Its held results have numbers no other result of the page has or had, so a click on a result that has
/// been replaced since finds nothing instead of another result's item.
/// </summary>
sealed class CrossedResult(ResultTree tree, int firstHeld)
{
    public ResultTree Tree => tree;
    public Dictionary Root { get; } = PlainData.ToGodot(tree.Root, firstHeld);
    public int NextHeld => firstHeld + tree.Held.Count;

    public Result? Held(int number) => number >= firstHeld && number < NextHeld ? tree.Held[number - firstHeld] : null;
}
