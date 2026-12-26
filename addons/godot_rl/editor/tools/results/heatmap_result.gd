@tool
extends RefCounted
## The fields of a Heatmap result. Written in C# by GodotRL.Tools.HeatmapResultKind.

enum RLColorScale { SEQUENTIAL, DIVERGING }


class RLKeys:
	const ROWS := "rows"
	const COLUMNS := "columns"
	const VALUES := "values"
	const SCALE := "scale"
