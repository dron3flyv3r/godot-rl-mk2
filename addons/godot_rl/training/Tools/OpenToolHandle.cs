using System;
using Godot;
using Godot.Collections;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>One open tool as the page sees it. Main thread only; every call returns at once.</summary>
public partial class OpenToolHandle : RefCounted
{
    [GdMirror("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd", Member = "Page")]
    public static class Keys
    {
        /// <summary><c>phase</c> is a <see cref="ToolPhase"/> name in snake_case; <c>result</c> and <c>action_result</c> are result trees or absent.</summary>
        public const string Phase = "phase", Reason = "reason", Fraction = "fraction", ProgressText = "progress_text", Problems = "problems",
            Result = "result", ActionResult = "action_result", Inputs = "inputs", Options = "options", Actions = "actions";
        /// <summary>Of an input, an option or an action. <c>name</c> is what the methods take.</summary>
        public const string Name = "name", Label = "label";
        /// <summary>Of an input: only those with a picker and more than one candidate are listed. <c>chosen</c> is an Array of candidate keys.</summary>
        public const string Candidates = "candidates", Chosen = "chosen", IsList = "is_list";
        /// <summary>Of a candidate, beside its label.</summary>
        public const string Key = "key";
        /// <summary>Of an option (hidden ones are not listed): <c>control</c> is a <see cref="ToolOptionControl"/> name in snake_case; <c>min</c> and <c>max</c> are absent without a limit; <c>value</c> is null when empty.</summary>
        public const string Control = "control", Value = "value", Min = "min", Max = "max", IsWhole = "is_whole", IsOptional = "is_optional", Help = "help";
    }

    /// <summary>The page now, or an empty Dictionary when nothing changed since the last call. Call it each frame while on screen; it also follows live inputs.</summary>
    public Dictionary Poll() => throw new NotImplementedException();

    public void ChooseInputs(string input, string[] keys) => throw new NotImplementedException();
    public void SetOption(string option, Variant value) => throw new NotImplementedException();
    public void Press(string action) => throw new NotImplementedException();
    public void Cancel() => throw new NotImplementedException();

    /// <summary>A click on a row of the table whose tree node carries <paramref name="held"/>; <paramref name="ofAction"/> when it is in the action's result.</summary>
    public void Pick(int held, int row, bool ofAction) => throw new NotImplementedException();

    /// <summary>
    /// The tool's own page (an RLToolView), or null: then the page draws the result and the option controls itself. The bridge frees it
    /// before an unload. <paramref name="drawResult"/> takes a result tree and gives the editor's Control for it, for <c>Place</c> and <c>Slot</c>;
    /// <paramref name="drawOptions"/> gives the option controls, for <c>Options()</c>.
    /// </summary>
    public Control? BuildOwnPage(Callable drawResult, Callable drawOptions) => throw new NotImplementedException();

    /// <summary>The view of an own result (an RLResultView) at a tree node of kind "own"; a Label naming the type when it has none.</summary>
    public Control OwnResult(int held, bool ofAction) => throw new NotImplementedException();

    /// <summary>Inputs and options as they are now, for <see cref="ToolBridge.Open"/> later: plain data that fits a config file.</summary>
    public Dictionary Saved() => throw new NotImplementedException();

    public void Close() => throw new NotImplementedException();
}
