@tool
class_name RLRewardSource
extends Resource
## Twin of GodotRL.Keys.RewardSource: where a reward came from; totals per episode and "reward/<name>".
## Declared once in code as a static var, like every key. Unlike RLMetric, RLObservationKey and RLSetting
## (RefCounted: only code names them) it is a Resource, because a scene object picks one in the Inspector
## (a reward area's source export); it is still never named by a bare string.

@export var name: StringName
@export var label: String


func _init(name_: StringName = &"", label_ := "") -> void:
	name = name_
	label = label_


func metric_name() -> StringName:
	return StringName("reward/" + name)
