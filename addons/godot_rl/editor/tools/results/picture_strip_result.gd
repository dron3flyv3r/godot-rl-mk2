@tool
extends RefCounted
## The fields of a PictureStrip result. Written in C# by GodotRL.Tools.PictureStripResultKind.

enum RLStripLayout { ROW, GRID }


class RLKeys:
	const ITEMS := "items"
	const LAYOUT := "layout"
	const FORMAT := "format"
	const HAS_BARS := "has_bars"
	const PICTURE := "picture"
	const LABEL := "label"
	const VALUE := "value"
