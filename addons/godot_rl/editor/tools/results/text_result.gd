@tool
extends RefCounted
## The fields of a Text result. Written in C# by GodotRL.Tools.TextResultKind.

enum RLTextTone { NORMAL, GOOD, WARNING, PROBLEM }


class RLKeys:
	const VALUE := "value"
	const TONE := "tone"
