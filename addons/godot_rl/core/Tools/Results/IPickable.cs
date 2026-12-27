namespace GodotRL.Tools;

/// <summary>A result with items that can be clicked: a click sets an option of the tool, and the tool runs again. The item the option has now shows as chosen.</summary>
public interface IPickable
{
    /// <summary>The option a click sets, by property name; null while the items cannot be clicked.</summary>
    string? PickedOption { get; }
    /// <summary>How many items there are to click.</summary>
    int PickCount { get; }
    /// <summary>What a click on <paramref name="item"/> sets the option to.</summary>
    object? PickedValue(int item);
    /// <summary>What the option is set to now, so its item shows as chosen; null for nothing.</summary>
    object? ChosenValue { get; }
}
