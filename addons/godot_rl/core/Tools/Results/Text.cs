namespace GodotRL.Tools;

public enum TextTone : byte { Normal, Good, Warning, Problem }

public sealed record Text(string Value, TextTone Tone = TextTone.Normal) : Result;
