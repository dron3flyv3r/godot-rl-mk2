using Godot;
using Godot.Collections;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>One open tool as the page sees it. Main thread only; every call returns at once.</summary>
public partial class OpenToolHandle : RefCounted
{
    [GdMirror("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd", Member = "RLPage")]
    public static class Keys
    {
        /// <summary><c>phase</c> is a <see cref="ToolPhase"/> name in snake_case; <c>result</c> and <c>action_result</c> are result trees or absent; the
        /// same result is the same Dictionary (<c>is_same</c>). <c>missing_input</c> names the input whose lack
        /// makes the tool unavailable, else "". <c>own_page</c> is true while the tool has a page of its own to build; it turns false when
        /// that page failed, which is freed by then, and the normal page takes its place.</summary>
        public const string Phase = "phase", Reason = "reason", MissingInput = "missing_input", Fraction = "fraction", ProgressText = "progress_text", Problems = "problems",
            Result = "result", ActionResult = "action_result", OwnPage = "own_page", Inputs = "inputs", Options = "options", Actions = "actions";
        /// <summary>Of an input, an option or an action. <c>name</c> is what the methods take.</summary>
        public const string Name = "name", Label = "label";
        /// <summary>Of an input: every one whose kind has a picker is listed. <c>kind</c> is its <see cref="ToolInputKind"/>'s id; <c>chosen</c> is an Array of candidate keys.</summary>
        public const string Kind = "kind", Candidates = "candidates", Chosen = "chosen", IsList = "is_list";
        /// <summary>Of a candidate, beside its label.</summary>
        public const string Key = "key";
        /// <summary>Of an option (hidden ones are not listed): <c>control</c> is a <see cref="ToolOptionControl"/> name in snake_case; <c>min</c> and <c>max</c> are absent without a limit; <c>value</c> is null when empty.</summary>
        public const string Control = "control", Value = "value", Min = "min", Max = "max", IsWhole = "is_whole", IsOptional = "is_optional", Help = "help";
    }

    /// <summary>Not a Godot value, so it is null in a handle that was kept over a build: that one is dead and answers like a closed one.</summary>
    OpenPage? _page;

    internal static OpenToolHandle Of(OpenPage page) => new() { _page = page };

    /// <summary>The page now, or an empty Dictionary when nothing changed since the last call. Call it each frame while on screen; it also follows live inputs.</summary>
    public Dictionary Poll() => _page is { IsClosed: false } ? _page.Poll() : [];

    public void ChooseInputs(string input, string[] keys) => _page?.ChooseInputs(input, keys);
    public void SetOption(string option, Variant value) => _page?.SetOption(option, value);
    public void Press(string action) => _page?.Press(action);
    public void Cancel() => _page?.Session.Cancel();

    /// <summary>A click on an item (a table's row, a picture of a strip) of the result whose tree node carries <paramref name="held"/>; <paramref name="ofAction"/> when it is in the action's result.</summary>
    public void Pick(int held, int index, bool ofAction) => _page?.Pick(held, index, ofAction);

    /// <summary>
    /// The tool's own page (an RLToolView), or null: then the page draws the result and the option controls itself. The bridge frees it
    /// before an unload and when the handle is closed. It is empty until the tool has its inputs. <paramref name="drawResult"/> takes a result tree and gives the editor's Control for it, for <c>Place</c> and <c>Slot</c>;
    /// <paramref name="updateResult"/> takes such a Control and a newer tree and shows it there, or gives false when that takes another Control;
    /// <paramref name="drawOptions"/> gives the option controls, for <c>Options()</c>.
    /// All are methods of an object: Godot loses a lambda or a bound Callable on its way to C#.
    /// </summary>
    public Control? BuildOwnPage(Callable drawResult, Callable updateResult, Callable drawOptions) => _page?.BuildOwn(drawResult, updateResult, drawOptions);

    /// <summary>The view of an own result (an RLResultView) at a tree node of kind "own"; a Label naming the type when it has none.</summary>
    public Control OwnResult(int held, bool ofAction) => _page?.OwnResult(held, ofAction) ?? new Label();

    /// <summary>Inputs and options as they are now, for <see cref="ToolBridge.Open"/> later: plain data that fits a config file. After it is closed, as they were then.</summary>
    public Dictionary Saved() => _page?.Saved() ?? [];

    public void Close() => _page?.Close();
}
