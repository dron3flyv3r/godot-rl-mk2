@tool
extends RefCounted
## The fields of a Heatmap result. Written in C# by GodotRL.Tools.HeatmapResultKind.

enum RLColorScale { SEQUENTIAL, DIVERGING }


class RLKeys:
	const ROWS := "rows"
	const COLUMNS := "columns"
	const VALUES := "values"
	const SCALE := "scale"
	const LOW_TITLE := "low_title"
	const HIGH_TITLE := "high_title"
	const COLUMN_NAME := "column_name"
	const BANDS := "bands"
	const BANDS_TITLE := "bands_title"
	const LABEL := "label"
	const FIRST := "first"
	const COUNT := "count"
