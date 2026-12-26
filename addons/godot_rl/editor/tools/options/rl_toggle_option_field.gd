@tool
class_name RLToggleOptionField
extends RLToolOptionField
## On or off: a check box with the option's name. One that may have no value is a choice of three.

const NOT_SET := "Not set"
const OFF := "Off"
const ON := "On"

## Null for an option that may have no value.
var check: CheckBox
## Null for one that always has a value.
var choice: OptionButton


func control_name() -> StringName:
	return &"toggle"


func build(option: RLToolOption) -> Control:
	if option.is_optional:
		choice = OptionButton.new()
		for text: String in [NOT_SET, OFF, ON]:
			choice.add_item(text)
		choice.tooltip_text = option.help
		choice.item_selected.connect(func(index: int) -> void:
			edited.emit(null if index == 0 else choice.get_item_text(index) == ON, RLEditQueue.RLPace.NOW))
		return choice
	check = CheckBox.new()
	check.text = option.label
	check.tooltip_text = option.help
	check.toggled.connect(func(on: bool) -> void: edited.emit(on, RLEditQueue.RLPace.NOW))
	return check


func show(option: RLToolOption) -> void:
	if choice != null:
		choice.select(0 if option.value == null else 2 if option.value else 1)
	else:
		check.set_pressed_no_signal(option.value == true)


func set_enabled(enabled: bool) -> void:
	(check if choice == null else choice).disabled = not enabled


func needs_caption() -> bool:
	return choice != null
