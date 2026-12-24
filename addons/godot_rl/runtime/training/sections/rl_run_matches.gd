@tool
class_name RLRunMatches
extends RLRunSection
## How the matches of a run ended (run.json and status section "matches"): how many there were, their mean game time, and for
## each side the latest results of its newest version, in whole matches and against each kind of opponent. Empty for a run
## without matches. Written in C# by GodotRL.Matches.RunMatches.


class RLKeys:
	const SECTION := "matches"
	const COUNT := "count"
	const MEAN_SECONDS := "mean_seconds"
	const SIDES := "sides"
	const NAME := "name"
	const WON := "won"
	const DRAW := "draw"
	const LOST := "lost"
	const AGAINST := "against"
	const KIND := "kind"


## Who a side played against. Mirrors GodotRL.SelfPlay.CastKind.
enum RLOpponentKind {
	## The newest version of the other side.
	LIVE,
	## A version saved earlier in the run.
	SAVED,
	## A listed opponent, or a side of the scene that does not train.
	FIXED,
}


## How many of the latest matches ended each way.
class RLResults:
	var won := 0
	var draw := 0
	var lost := 0


	func total() -> int:
		return won + draw + lost


class RLMatchSide:
	## Its behaviors, joined with " + ".
	var name := ""
	var results := RLResults.new()
	## By Opponent; only the kinds it met.
	var against: Dictionary[RLOpponentKind, RLResults] = {}


var count := 0
## Game time; null before a match ended.
var mean_seconds: Variant = null
var sides: Array[RLMatchSide] = []


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	count = int(data.get(RLKeys.COUNT, 0))
	mean_seconds = number_or_null(data.get(RLKeys.MEAN_SECONDS))
	sides.clear()
	for entry: Variant in data.get(RLKeys.SIDES, []):
		if entry is Dictionary:
			sides.append(_side(entry))


func has_matches() -> bool:
	return count > 0


## The side with this name, or null.
func side(name: String) -> RLMatchSide:
	for known in sides:
		if known.name == name:
			return known
	return null


static func _side(data: Dictionary) -> RLMatchSide:
	var side_ := RLMatchSide.new()
	side_.name = text_of(data, RLKeys.NAME)
	side_.results = results_of(data)
	for entry: Variant in data.get(RLKeys.AGAINST, []):
		if entry is Dictionary:
			side_.against[RLOpponentKind.get(text_of(entry, RLKeys.KIND).to_upper(), RLOpponentKind.LIVE)] = results_of(entry)
	return side_


## The results written into `data`; all 0 when it holds none.
static func results_of(data: Dictionary) -> RLResults:
	var results := RLResults.new()
	results.won = int(data.get(RLKeys.WON, 0))
	results.draw = int(data.get(RLKeys.DRAW, 0))
	results.lost = int(data.get(RLKeys.LOST, 0))
	return results
