@tool
extends HBoxContainer
## "Stop after": a number of steps or of whole episodes. It keeps the number chosen for each. Preloaded, no class_name.

const RLSegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")
const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")

signal changed()

enum RLUnit { STEPS, EPISODES }

const DEFAULT_STEPS := 1000
const DEFAULT_EPISODES := 50
const NAMES: Dictionary[RLUnit, String] = {RLUnit.STEPS: "Steps", RLUnit.EPISODES: "Episodes"}
const CHOICES: Dictionary[RLUnit, Array] = {
	RLUnit.STEPS: [500, 1000, 2000, 5000, 10000],
	RLUnit.EPISODES: [20, 50, 100, 200, 500],
}
const DEFAULTS: Dictionary[RLUnit, int] = {RLUnit.STEPS: DEFAULT_STEPS, RLUnit.EPISODES: DEFAULT_EPISODES}

var units := RLSegmentedControl.new()
var numbers := OptionButton.new()

var _chosen: Dictionary[RLUnit, int] = DEFAULTS.duplicate()


func _init(unit: RLUnit, steps: int, episodes: int) -> void:
	_choose(RLUnit.STEPS, steps)
	_choose(RLUnit.EPISODES, episodes)
	for each: RLUnit in RLUnit.values():
		units.add_option(NAMES[each], null, each)
	units.select_id(unit)
	numbers.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(units)
	add_child(numbers)
	_fill()
	units.selected_changed.connect(func(_index: int) -> void:
		_fill()
		changed.emit())
	numbers.item_selected.connect(func(_index: int) -> void:
		_chosen[unit_shown()] = numbers.get_selected_id()
		changed.emit())


func unit_shown() -> RLUnit:
	return units.selected_id() as RLUnit


## The number chosen for `unit`, also while the other is shown.
func number_of(unit: RLUnit) -> int:
	return _chosen[unit]


## A number that is not offered (any more) leaves the default.
func _choose(unit: RLUnit, number: int) -> void:
	if CHOICES[unit].has(number):
		_chosen[unit] = number


func _fill() -> void:
	numbers.clear()
	for number: int in CHOICES[unit_shown()]:
		numbers.add_item(NumberText.grouped(number), number)
	numbers.select(numbers.get_item_index(_chosen[unit_shown()]))
