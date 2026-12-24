@tool
extends RefCounted
## Who plays a side of a match now, as the Agent dock shows it. In training the C# engine answers (AcademyRunner.PlayerOf, Keys);
## else it is what the agent's behavior or the launch says. Preloaded, no class_name.


class RLKeys:
	const KIND := "kind"
	const NAME := "name"
	const VERSION := "version"
	const STEP := "step"
	const RATING := "rating"


## Mirrors GodotRL.Academy.SidePlayerKind.
enum RLKind {
	## The newest policy of the run.
	NEWEST,
	## A saved version of the run.
	SAVED,
	## An opponent listed in RLSelfPlay.
	LISTED,
	## A model file.
	MODEL,
	HEURISTIC,
	RANDOM,
}

var kind := RLKind.NEWEST
var name := ""
var version := 0
## The step the version was saved at.
var step := 0
## Null where there is no rating.
var rating: Variant = null


func read(data: Dictionary) -> void:
	kind = int(data.get(RLKeys.KIND, RLKind.NEWEST)) as RLKind
	name = String(data.get(RLKeys.NAME, ""))
	version = int(data.get(RLKeys.VERSION, 0))
	step = int(data.get(RLKeys.STEP, 0))
	rating = data.get(RLKeys.RATING)
