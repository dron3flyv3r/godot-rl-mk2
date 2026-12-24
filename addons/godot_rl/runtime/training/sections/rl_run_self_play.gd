@tool
class_name RLRunSelfPlay
extends RLRunSection
## The opponents of a self-play run (run.json and status section "self_play"): each line-up's rating, its saved versions and
## the listed opponents, with how the newest version of the other side did against each. Empty for a run without self-play.
## Written in C# by GodotRL.SelfPlay.RunSelfPlay.


class RLKeys:
	const SECTION := "self_play"
	const POOL_SIZE := "pool_size"
	const LINE_UPS := "line_ups"
	const NAME := "name"
	const BEHAVIORS := "behaviors"
	const RATING := "rating"
	const KEEPS_VERSIONS := "keeps_versions"
	const STEPS_TO_NEXT := "steps_to_next"
	const VERSIONS := "versions"
	const OPPONENTS := "opponents"
	const ID := "id"
	const STEP := "step"
	const FOLDER := "folder"
	const WON := "won"
	const DRAW := "draw"
	const LOST := "lost"


## A saved version of a line-up.
class RLVersion:
	var id := 0
	var step := 0
	var rating := 0.0
	## Holds a <behavior>.rlmodel for each behavior of the line-up; relative to the run's folder.
	var folder := ""
	## Of the newest agents against it.
	var results := RLRunMatches.RLResults.new()


## A listed opponent: a bot or a trained model.
class RLListedOpponent:
	var name := ""
	var rating := 0.0
	## Holds its models as a version's folder does; empty for your heuristic.
	var folder := ""
	var results := RLRunMatches.RLResults.new()


## The behaviors that play one side together.
class RLLineUp:
	## The name of its sides in the matches section.
	var name := ""
	var behaviors := PackedStringArray()
	var rating := 0.0
	## False for a side that always plays its newest version.
	var keeps_versions := false
	var steps_to_next := 0
	## Oldest first.
	var versions: Array[RLVersion] = []
	var opponents: Array[RLListedOpponent] = []


var pool_size := 0
var line_ups: Array[RLLineUp] = []


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	pool_size = int(data.get(RLKeys.POOL_SIZE, 0))
	line_ups.clear()
	for entry: Variant in data.get(RLKeys.LINE_UPS, []):
		if entry is Dictionary:
			line_ups.append(_line_up(entry))


func has_self_play() -> bool:
	return not line_ups.is_empty()


## The line-up with this name, or null.
func line_up(name: String) -> RLLineUp:
	for known in line_ups:
		if known.name == name:
			return known
	return null


static func _line_up(data: Dictionary) -> RLLineUp:
	var line_up_ := RLLineUp.new()
	line_up_.name = text_of(data, RLKeys.NAME)
	line_up_.behaviors = PackedStringArray(data.get(RLKeys.BEHAVIORS, []))
	line_up_.rating = float(data.get(RLKeys.RATING, 0.0))
	line_up_.keeps_versions = bool(data.get(RLKeys.KEEPS_VERSIONS, false))
	line_up_.steps_to_next = int(data.get(RLKeys.STEPS_TO_NEXT, 0))
	for entry: Variant in data.get(RLKeys.VERSIONS, []):
		if entry is Dictionary:
			line_up_.versions.append(_version(entry))
	for entry: Variant in data.get(RLKeys.OPPONENTS, []):
		if entry is Dictionary:
			line_up_.opponents.append(_opponent(entry))
	return line_up_


static func _version(data: Dictionary) -> RLVersion:
	var version := RLVersion.new()
	version.id = int(data.get(RLKeys.ID, 0))
	version.step = int(data.get(RLKeys.STEP, 0))
	version.rating = float(data.get(RLKeys.RATING, 0.0))
	version.folder = text_of(data, RLKeys.FOLDER)
	version.results = RLRunMatches.results_of(data)
	return version


static func _opponent(data: Dictionary) -> RLListedOpponent:
	var opponent := RLListedOpponent.new()
	opponent.name = text_of(data, RLKeys.NAME)
	opponent.rating = float(data.get(RLKeys.RATING, 0.0))
	opponent.folder = text_of(data, RLKeys.FOLDER)
	opponent.results = RLRunMatches.results_of(data)
	return opponent
