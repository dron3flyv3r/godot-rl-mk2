@tool
class_name RLRunDescription
extends RLRunSection
## What a run is (run.json and status section "run"): its name, behavior, scene, seed, start time, and the algorithm it
## trains with: its id ("ppo"), label ("PPO"), every setting as its schema wrote them, and its summary: the few
## settings that tell runs apart, each a caption and its value in words, in the order the algorithm declares them.


class RLKeys:
	const SECTION := "run"
	const NAME := "name"
	const FROM := "from"
	const BEHAVIOR := "behavior"
	const SCENE := "scene"
	const SEED := "seed"
	const STARTED := "started"
	const ALGORITHM := "algorithm"
	const ALGORITHM_LABEL := "algorithm_label"
	const ALGORITHM_SETTINGS := "algorithm_settings"
	const ALGORITHM_SUMMARY := "algorithm_summary"


## The run's name; empty when the run is known by its folder.
var run_name := ""
## The run and the time into it this one went on from; empty for a run that began at the beginning.
var from := ""
var behavior := ""
var scene := ""
@warning_ignore("shadowed_global_identifier")
var seed: Variant = null
## When the run started (ISO 8601, UTC); empty when unknown.
var started := ""
var algorithm := ""
var algorithm_label := ""
var algorithm_settings := {}
## Caption -> value ("Learning rate" -> "0.0003 → 0"), in order.
var algorithm_summary := {}


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	run_name = text_of(data, RLKeys.NAME)
	from = text_of(data, RLKeys.FROM)
	behavior = text_of(data, RLKeys.BEHAVIOR)
	scene = text_of(data, RLKeys.SCENE)
	seed = whole_or_null(data.get(RLKeys.SEED))
	started = text_of(data, RLKeys.STARTED)
	algorithm = text_of(data, RLKeys.ALGORITHM)
	algorithm_label = text_of(data, RLKeys.ALGORITHM_LABEL, algorithm)
	var settings: Variant = data.get(RLKeys.ALGORITHM_SETTINGS)
	algorithm_settings = settings if settings is Dictionary else {}
	var summary: Variant = data.get(RLKeys.ALGORITHM_SUMMARY)
	algorithm_summary = {}
	if summary is Dictionary:
		for caption in summary:
			algorithm_summary[String(caption)] = String(summary[caption])
