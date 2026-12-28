@tool
extends RefCounted
## A cell of a DataTable that is more than a plain value: it has a colour or a text of its own, or draws itself. A kind of cell extends
## this. The column sorts by `value`. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## A String, bool, int or float. An empty text sorts last.
var value: Variant = ""


func _init(value_: Variant = "") -> void:
	value = value_


## What stands in the cell.
func text() -> String:
	return str(value)


func tooltip() -> String:
	return text()


func color(control: Control) -> Color:
	return RLTheme.text(control)


## Whether draw() fills the cell; text() is not shown then.
func is_drawn() -> bool:
	return false


## Draws the cell into `area` of `control`.
func draw(_control: Control, _area: Rect2) -> void:
	pass


## The value as a file of the table has it.
func exported() -> Variant:
	return value


## The plain value of any cell.
static func value_of(cell: Variant) -> Variant:
	return cell.value if cell is Object else cell
