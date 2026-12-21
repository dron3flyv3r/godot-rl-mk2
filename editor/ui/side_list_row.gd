@tool
extends RefCounted
## One row of a SideList: what the row stands for (`item`, the owner's object: a RunEntry, a model), its text and dim
## detail, its tooltip, and an optional colour square that the user toggles (a run shown in the charts or not). The
## owner fills the record, hands it to the list, and after changing a field asks the list to refresh_rows(). Preloaded,
## no class_name.

## The owner's object this row stands for; the list hands it back untouched.
var item: Variant
var text := ""
## Dim text at the row's right end ("152k · 1.44").
var detail := ""
var tooltip := ""
## Whether the row has a colour square; a row without one shows no square, open or in the rail.
var has_swatch := false
var swatch := Color()
## Whether the colour square is filled; the user flips it by clicking the square when swatch_toggles.
var toggled := true
## Whether a click on the colour square flips it (a run shown in the charts or not); false: the square only shows the
## colour, and a click on it selects the row.
var swatch_toggles := true
## Words the filter matches besides the text (a run's whole name, its behavior, its scene).
var keywords := ""


func _init(item_: Variant = null, text_ := "", detail_ := "") -> void:
	item = item_
	text = text_
	detail = detail_


## Gives the row a colour square in `color`, filled when `on`, flipped by a click when `toggles`.
func with_swatch(color: Color, on := true, toggles := true) -> RefCounted:
	has_swatch = true
	swatch = color
	toggled = on
	swatch_toggles = toggles
	return self


## Whether the filter text `needle` (lower case, not empty) is in the row's text or keywords.
func matches(needle: String) -> bool:
	return text.to_lower().contains(needle) or keywords.to_lower().contains(needle)
