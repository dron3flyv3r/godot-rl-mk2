@tool
class_name RLRunDescription
extends RLRunSection
## What a run is (run.json and status section "run"): its name, behavior, scene, seed, start time, and the algorithm it
## trains with: its id ("ppo"), label ("PPO") and every setting as its schema wrote them.


class Keys:
	const SECTION := "run"
	const NAME := "name"
	const BEHAVIOR := "behavior"
	const SCENE := "scene"
	const SEED := "seed"
	const STARTED := "started"
	const ALGORITHM := "algorithm"
	const ALGORITHM_LABEL := "algorithm_label"
	const ALGORITHM_SETTINGS := "algorithm_settings"


## The run's name; empty when the run is known by its folder.
var run_name := ""
var behavior := ""
var scene := ""
var seed: Variant = null
## When the run started (ISO 8601, UTC); empty when unknown.
var started := ""
var algorithm := ""
var algorithm_label := ""
var algorithm_settings := {}


func key() -> StringName:
	return Keys.SECTION


func read(data: Dictionary) -> void:
	run_name = text_of(data, Keys.NAME)
	behavior = text_of(data, Keys.BEHAVIOR)
	scene = text_of(data, Keys.SCENE)
	seed = whole_or_null(data.get(Keys.SEED))
	started = text_of(data, Keys.STARTED)
	algorithm = text_of(data, Keys.ALGORITHM)
	algorithm_label = text_of(data, Keys.ALGORITHM_LABEL, algorithm)
	var settings: Variant = data.get(Keys.ALGORITHM_SETTINGS)
	algorithm_settings = settings if settings is Dictionary else {}
