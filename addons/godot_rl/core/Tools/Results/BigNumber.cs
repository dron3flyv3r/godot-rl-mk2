namespace GodotRL.Tools;

/// <summary>The one number a card is about, written large ("96%"), and beside it what it is made of ("45 of 47").</summary>
public sealed record BigNumber(string Value, string Note = "") : Result;
