@tool
extends RefCounted
## The fields of a Text result. Written in C# by GodotRL.Tools.TextResultKind.

enum RLTextTone { NORMAL, GOOD, WARNING, PROBLEM, NOTE }


class RLKeys:
	const VALUE := "value"
	const TONE := "tone"
