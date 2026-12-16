@tool
class_name RLMetric
extends RefCounted
## Twin of GodotRL.Keys.Metric: a typed metric key, declared once as a static var. Game metrics live under
## "game/" (RLMetric.game). Names follow the C# rules (lowercase snake_case segments split by "/", a dotted
## owner first for outside code); the label defaults to the last segment in words, like C#.
## Declare one with its static factory (RLMetric.game(&"score")), the style of every GDScript key.

## Mirrors GodotRL.Keys.MetricGroup.
enum MetricGroup { EPISODE, EVALUATION, LEARNING, REWARD, CURRICULUM, PERFORMANCE, GAME }
## Mirrors GodotRL.Keys.MetricFormat.
enum MetricFormat { NUMBER, PERCENT, DURATION, COUNT }
## Mirrors GodotRL.Keys.Reduce.
enum Reduce { MEAN, SUM, LAST, MIN, MAX }

## Same code as C# KeyIndex.InvalidName.
const INVALID_NAME := &"key.invalid_name"
const GAME_PREFIX := "game/"

var name: StringName
var label: String
var group: MetricGroup
var format: MetricFormat
var reduce: Reduce


func _init(name_: StringName, group_ := MetricGroup.GAME, format_ := MetricFormat.NUMBER, reduce_ := Reduce.MEAN, label_ := "") -> void:
	if not is_valid_name(name_):
		RLLog.error_once(INVALID_NAME, "Key name '%s' is not lowercase snake_case segments split by '/'." % name_, String(name_))
	name = name_
	group = group_
	format = format_
	reduce = reduce_
	label = label_ if not label_.is_empty() else label_of(name_)


## A game metric: "game/<name>".
static func game(name_: StringName, format_ := MetricFormat.NUMBER, reduce_ := Reduce.MEAN, label_ := "") -> RLMetric:
	return RLMetric.new(StringName(GAME_PREFIX + name_), MetricGroup.GAME, format_, reduce_, label_)


## The C# path rule (RLKeyName).
static func is_valid_name(name_: StringName) -> bool:
	return RLKeyName.is_valid_path(name_)


## The C# label rule: the last segment (after "/" or "."), underscores as spaces, the first letter capitalized.
static func label_of(name_: StringName) -> String:
	var text := String(name_)
	var cut := maxi(text.rfind("/"), text.rfind("."))
	var last := text.substr(cut + 1).replace("_", " ")
	if last.is_empty():
		return text
	return last[0].to_upper() + last.substr(1)
