@tool
@abstract
class_name RLRunModelKind
extends RefCounted
## One kind of model file a run keeps (the latest, the best, the best of a lesson, ...). A kind is one class_name script
## extending this, found among the project's global classes (RunModelKinds); the run folder, the Runs and Models pages and the
## export dialog read what a kind looks like and how to word it from these methods, never from which kind it is. A new
## kind (the best of an evaluation, say) is one new file.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")


## The kind's id: snake_case, unique.
@abstract func id() -> StringName


## The kind's name where a model is chosen and where the run's files are listed ("Best model").
@abstract func label() -> String


## The models of this kind in a behavior's run folder.
@abstract func models_in(folder: String) -> Array[RunModel]


## Where the kind comes among the files a run kept (lower first).
func order() -> int:
	return 0


## Where the kind comes among the choices of the export dialog (lower first).
func export_order() -> int:
	return order()


## The run keeps one model of this kind for each curriculum lesson.
func is_per_lesson() -> bool:
	return false


## The Models page lists this kind's models among the models of runs.
func is_listed_from_runs() -> bool:
	return false


## The Runs page lists this kind's files among the files the run kept.
func is_listed_in_files() -> bool:
	return true


## The caption of the row that lists this kind among the run's files ("Model").
func files_caption() -> String:
	return label()


## The kind in a line of a list ("best").
func short_name() -> String:
	return label().to_lower()


## What one model of this kind is called ("Best of lesson 2").
func name_of(_model: RunModel) -> String:
	return label()


## The row of the Runs page's files for the models of this kind: "best.rlmodel · 35 KB".
func files_text(models: Array[RunModel]) -> String:
	var file := FileAccess.open(models[0].path, FileAccess.READ)
	return "%s · %s" % [models[0].path.get_file(), RunText.size(file.get_length())] if file != null else ""


## The part of a project file name that tells this model from the run's other kinds ("_lesson_2"); empty for none.
func export_suffix(_model: RunModel) -> String:
	return ""


## The model's line in the Models page's list ("best · 1.43").
func list_detail(run: RunFolder, _model: RunModel) -> String:
	var reward: Variant = reward_of(run.section(RLRunProgress))
	return "%s · %s" % [short_name(), String.num(float(reward), 2)] if reward != null else short_name()


## The reward that goes with a model of this kind, or null.
func reward_of(progress: RLRunProgress) -> Variant:
	return progress.reward


## What the export dialog adds to the choice's name ("reward 1.31"); empty for nothing.
func choice_detail(_run: RunFolder) -> String:
	return ""


## What the export dialog says under the choice.
@abstract func choice_explanation(run: RunFolder) -> String
