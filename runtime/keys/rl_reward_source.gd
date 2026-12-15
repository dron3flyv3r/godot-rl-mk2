@tool
class_name RLRewardSource
extends Resource
## Twin of GodotRL.Keys.RewardSource: where a reward came from; totals per episode and "reward/<name>".

@export var name: StringName
@export var label: String


func _init(name_: StringName = &"", label_ := "") -> void:
	name = name_
	label = label_


func metric_name() -> StringName:
	return StringName("reward/" + name)
