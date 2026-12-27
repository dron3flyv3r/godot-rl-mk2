namespace GodotRL.Tools;

/// <summary>The page's control for an option. <see cref="Buttons"/> is a <see cref="Choice"/> whose option asks for <see cref="OptionLook.Buttons"/>. An option that needs another one is <see cref="OptionAttribute.Hidden"/> and edited by the tool's own view.</summary>
public enum ToolOptionControl : byte { None, Number, Toggle, Choice, Text, Folder, Buttons }
