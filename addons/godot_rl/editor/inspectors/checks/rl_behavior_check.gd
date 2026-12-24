@tool
class_name RLBehaviorCheck
extends RLInspectionCheck
## A behavior's settings against each other and against the scene: an algorithm that is set but not used, an override with
## nothing to override with, a behavior that trains with no algorithm anywhere, a playing behavior with no model.

const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

## Error: The behavior's Override Algorithm is on, but its Algorithm is empty.
## Fix: Set the behavior's Algorithm (for example New RLPpoConfig), or turn Override Algorithm off.
const OVERRIDE_WITHOUT_ALGORITHM := &"inspector.override_without_algorithm"
const NO_ALGORITHM := &"inspector.no_algorithm"
## Warning: The behavior's Mode is Inference, but no Model is set.
## Fix: Set the behavior's Model to a trained .rlmodel file, or set Mode to Train or Heuristic.
const NO_MODEL := &"inspector.no_model"


func handles(object: Object) -> bool:
	return object is RLBehavior


func problems(object: Object, context: RLEditorContext) -> Array[RLDiagnostic]:
	var behavior := object as RLBehavior
	var found: Array[RLDiagnostic] = []
	if behavior.algorithm_ignored():
		found.append(problem(RLDiagnostic.RLSeverity.WARNING, &"behavior.algorithm_ignored", "algorithm",
				"An algorithm is set but Override Algorithm is off, so the Academy's default is used."))
	if behavior.override_algorithm and behavior.algorithm == null:
		found.append(problem(RLDiagnostic.RLSeverity.ERROR, OVERRIDE_WITHOUT_ALGORITHM, "algorithm",
				"Override Algorithm is on but no algorithm is set."))
	var academy := EditedScene.academy_for(context)
	if academy != null and behavior.mode == RLBehavior.BehaviorMode.TRAIN and not behavior.override_algorithm and academy.default_algorithm == null:
		found.append(problem(RLDiagnostic.RLSeverity.WARNING, NO_ALGORITHM, "algorithm",
				"Nothing to train with: set the Academy's Default Algorithm or override the algorithm here."))
	if behavior.mode == RLBehavior.BehaviorMode.INFERENCE and behavior.model == null:
		found.append(problem(RLDiagnostic.RLSeverity.WARNING, NO_MODEL, "model", "Mode is INFERENCE but no model is set."))
	return found
