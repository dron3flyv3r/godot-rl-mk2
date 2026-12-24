@tool
class_name RLMetric
extends RefCounted
## A number from your game that training charts, such as the distance left to the goal. Declare it once as a static
## variable with RLMetric.game() and write it with record().
##
## Twin of GodotRL.Keys.Metric. Game metrics live under "game/". Names follow the C# rules (lowercase snake_case
## segments split by "/", a dotted owner first for outside code); the label defaults to the last segment in words,
## like C#. Declare one with its static factory (RLMetric.game(&"score")), the style of every GDScript key.

## The group a chart is shown in; game metrics are in GAME.
##
## Mirrors GodotRL.Keys.MetricGroup.
enum RLMetricGroup { EPISODE, EVALUATION, LEARNING, REWARD, CURRICULUM, PERFORMANCE, GAME }
## How the value is shown: NUMBER, PERCENT, DURATION or COUNT.
##
## Mirrors GodotRL.Keys.MetricFormat.
enum RLMetricFormat { NUMBER, PERCENT, DURATION, COUNT }
## How the values recorded between two training updates become one point of the chart: their MEAN, SUM, LAST,
## MIN or MAX.
##
## Mirrors GodotRL.Keys.Reduce.
enum RLReduce { MEAN, SUM, LAST, MIN, MAX }

## Same code as C# KeyIndex.InvalidName.
const INVALID_NAME := &"key.invalid_name"
const GAME_PREFIX := "game/"

## The full name, such as game/missed_by.
var name: StringName
## The name in words.
var label: String
## Where its chart is shown.
var group: RLMetricGroup
## How its value is shown.
var format: RLMetricFormat
## How several recorded values become one.
var reduce: RLReduce


func _init(name_: StringName, group_ := RLMetricGroup.GAME, format_ := RLMetricFormat.NUMBER, reduce_ := RLReduce.MEAN, label_ := "") -> void:
	if not is_valid_name(name_):
		RLLog.error_once(INVALID_NAME, "Key name '%s' is not lowercase snake_case segments split by '/'." % name_, String(name_))
	name = name_
	group = group_
	format = format_
	reduce = reduce_
	label = label_ if not label_.is_empty() else label_of(name_)


## A metric of your game, named game/<name>. An empty label_ becomes the name in words.
static func game(name_: StringName, format_ := RLMetricFormat.NUMBER, reduce_ := RLReduce.MEAN, label_ := "") -> RLMetric:
	return RLMetric.new(StringName(GAME_PREFIX + name_), RLMetricGroup.GAME, format_, reduce_, label_)


# docs: internal
## The C# path rule (RLKeyName).
static func is_valid_name(name_: StringName) -> bool:
	return RLKeyName.is_valid_path(name_)


# docs: internal
## The C# label rule: the last segment (after "/" or "."), underscores as spaces, the first letter capitalized.
static func label_of(name_: StringName) -> String:
	var text := String(name_)
	var cut := maxi(text.rfind("/"), text.rfind("."))
	var last := text.substr(cut + 1).replace("_", " ")
	if last.is_empty():
		return text
	return last[0].to_upper() + last.substr(1)
