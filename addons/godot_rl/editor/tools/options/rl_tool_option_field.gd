@tool
@abstract
class_name RLToolOptionField
extends RefCounted
## How a tool's option is edited on its page. Each value of the C# enum GodotRL.Tools.ToolOptionControl has one subclass, found by its
## class: a new control is one new class_name file here and one new value there.

const RLToolOption := preload("res://addons/godot_rl/editor/tools/tool_option.gd")
const RLEditQueue := preload("res://addons/godot_rl/editor/tools/edit_queue.gd")

## The user changed the value (null: no value). `pace` says whether more may follow at once.
@warning_ignore("unused_signal")
signal edited(value: Variant, pace: RLEditQueue.RLPace)


## The ToolOptionControl it is for, in snake_case.
@abstract func control_name() -> StringName


## Makes the control, once. The value comes with show().
@abstract func build(option: RLToolOption) -> Control


## Shows the option's value and what can be chosen now.
@abstract func show(option: RLToolOption) -> void


## Whether the user is in the middle of a change, so another value must not be shown over it.
func is_editing() -> bool:
	return false


@abstract func set_enabled(enabled: bool) -> void


## False when the control says the option's name itself.
func needs_caption() -> bool:
	return true
