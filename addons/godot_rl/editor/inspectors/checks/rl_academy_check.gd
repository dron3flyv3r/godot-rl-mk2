@tool
class_name RLAcademyCheck
extends RLInspectionCheck
## What would stop an Academy from training what its scene holds: no behavior that trains, a behavior with no algorithm to
## train with, a default algorithm whose values are wrong.

const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const RLSceneCensus := preload("res://addons/godot_rl/editor/inspectors/support/scene_census.gd")
const ConfigChecks := preload("res://addons/godot_rl/editor/inspectors/support/config_checks.gd")

## Warning: The scene has agents, but none of their behaviors trains.
## Fix: Set a behavior's Mode to Train, or train in a training scene with RLArenaCopies (it trains a copy of its Play
## Behavior).
const NOTHING_TRAINS := &"inspector.nothing_trains"
## Warning: A behavior trains, but there is no algorithm to train it with.
## Fix: Set the Academy's Default Algorithm, or turn on the behavior's Override Algorithm and set its Algorithm.
const NO_ALGORITHM := &"inspector.no_algorithm"


func handles(object: Object) -> bool:
	return object is RLAcademy


func problems(object: Object, context: RLEditorContext) -> Array[RLDiagnostic]:
	var academy := object as RLAcademy
	var root := EditedScene.root(context)
	var census: RLSceneCensus = RLSceneCensus.of(root if root != null else EditedScene.top_of(academy))
	var found: Array[RLDiagnostic] = []
	var trains := false
	for use in census.uses:
		if not (use.in_copies or use.behavior.mode == RLBehavior.BehaviorMode.TRAIN):
			continue
		trains = true
		if use.behavior.algorithm_or(academy.default_algorithm) == null:
			found.append(problem(RLDiagnostic.RLSeverity.WARNING, NO_ALGORITHM, use.behavior.get_display_name(),
					"No algorithm to train with: set the Default Algorithm or override it on the behavior."))
	if census.agents > 0 and not trains:
		found.append(problem(RLDiagnostic.RLSeverity.WARNING, NOTHING_TRAINS, "", "No behavior trains in this scene."))
	for default_problem in ConfigChecks.problems_of(academy.default_algorithm):
		default_problem.path = "default_algorithm." + default_problem.path if not default_problem.path.is_empty() else "default_algorithm"
		found.append(default_problem)
	return found
