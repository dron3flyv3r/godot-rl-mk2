@tool
extends HBoxContainer
## A row of the Inspector that edits properties of an object in one line (a switch and the value it enables). The Inspector
## gives it its caption and, when the object changed under it (an undo), asks it to show the object again with refresh().
## Preloaded, no class_name.

## The row's name on the left; empty: the name of the property the row replaces.
var caption := ""


## Shows the object's values again.
func refresh() -> void:
	pass
