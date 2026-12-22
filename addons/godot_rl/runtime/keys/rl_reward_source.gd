@tool
class_name RLRewardSource
extends Resource
## A name for where a reward came from, so you can see each part of the reward on its own. Declare it once, as a
## static variable or a .tres file, and use that one everywhere.
##
## Twin of GodotRL.Keys.RewardSource. Unlike RLMetric, RLObservationKey and RLSetting
## (RefCounted: only code names them) it is a Resource, because a scene object picks one in the Inspector
## (a reward area's source export); it is still never named by a bare string.
##
## Key style, for every GDScript key: declare it once with a static factory named for what it builds,
## static var COIN := RLRewardSource.named(&"coin") or RLMetric.game(&"score"). new() keeps working.

## The name in the Agent dock and in the reward/<name> chart: lowercase words with underscores, such as reached.
@export var name: StringName
## A name in words for your own code. The Agent dock and the charts show name, not this.
@export var label: String


func _init(name_: StringName = &"", label_ := "") -> void:
	name = name_
	label = label_


## A new source with this name. Keep it in a static variable: each call makes another source, and an episode's
## totals are kept by source, not by name.
##
## Lowercase snake_case; a dotted owner first for outside code.
static func named(name_: StringName, label_ := "") -> RLRewardSource:
	return RLRewardSource.new(name_, label_)


## The name of this source's chart: reward/<name>.
func metric_name() -> StringName:
	return StringName("reward/" + name)
