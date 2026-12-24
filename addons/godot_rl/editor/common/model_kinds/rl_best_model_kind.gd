@tool
class_name RLBestModelKind
extends RLSingleFileModelKind
## The model with the highest mean reward over recent episodes.

const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")


func id() -> StringName:
	return &"best"


func label() -> String:
	return "Best model"


func file_name() -> String:
	return RLRunFolder.BEST


func order() -> int:
	return 10


func export_order() -> int:
	return 0


func is_listed_from_runs() -> bool:
	return true


func short_name() -> String:
	return "best"


func reward_of(progress: RLRunProgress) -> Variant:
	return progress.best_reward


func choice_detail(run: RLRunFolder) -> String:
	return "reward %s" % NumberText.reward((run.section(RLRunProgress) as RLRunProgress).best_reward)


func choice_explanation(run: RLRunFolder) -> String:
	var step: Variant = (run.section(RLRunProgress) as RLRunProgress).best_step
	return "Saved at %s steps (highest mean reward over recent episodes)" % NumberText.grouped(int(step if step != null else 0))
