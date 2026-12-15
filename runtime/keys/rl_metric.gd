class_name RLMetric
extends RefCounted
## Twin of GodotRL.Keys.Metric: a typed metric key. Game metrics live under "game/".

## Mirrors GodotRL.Keys.MetricGroup.
enum Group { EPISODE, EVALUATION, LEARNING, REWARD, CURRICULUM, PERFORMANCE, GAME }
## Mirrors GodotRL.Keys.MetricFormat.
enum Format { NUMBER, PERCENT, DURATION, COUNT }
## Mirrors GodotRL.Keys.Reduce.
enum Reduce { MEAN, SUM, LAST, MIN, MAX }

var name: StringName
var label: String
var group: Group
var format: Format
var reduce: Reduce


func _init(name_: StringName, group_ := Group.GAME, format_ := Format.NUMBER, reduce_ := Reduce.MEAN, label_ := "") -> void:
	name = name_
	group = group_
	format = format_
	reduce = reduce_
	label = label_ if not label_.is_empty() else String(name_).get_file().capitalize()


## A game metric: "game/<name>".
static func game(name_: StringName, format_ := Format.NUMBER, reduce_ := Reduce.MEAN, label_ := "") -> RLMetric:
	return RLMetric.new(StringName("game/" + name_), Group.GAME, format_, reduce_, label_)
