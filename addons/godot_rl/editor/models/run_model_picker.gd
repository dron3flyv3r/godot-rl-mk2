@tool
extends OptionButton
## The models a run kept (best, latest, the best of each lesson, ...) as a drop-down, in the order of the kinds'
## export_order(). What each is called and says about itself comes from its RLRunModelKind. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLRunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunModelKinds := preload("res://addons/godot_rl/editor/common/run_model_kinds.gd")

var _models: Array[RLRunModel] = []


## Lists the run's models and chooses `initial`; without one the first kind the Models page lists, else the first model.
func show_run(run: RLRunFolder, initial: RLRunModel = null) -> void:
	clear()
	_models.clear()
	for kind in RunModelKinds.for_export():
		for model in kind.models_in(run.path):
			var detail := kind.choice_detail(run)
			add_item("%s · %s" % [model.label(), detail] if not detail.is_empty() and not kind.is_per_lesson() else model.label())
			set_item_tooltip(_models.size(), kind.choice_explanation(run))
			_models.append(model)
	var index := _index_of(initial) if initial != null else _default_index()
	if index >= 0:
		select(index)


## The chosen model; null when the run kept none.
func selected_model() -> RLRunModel:
	return _models[selected] if selected >= 0 and selected < _models.size() else null


func models() -> Array[RLRunModel]:
	return _models


func _index_of(model: RLRunModel) -> int:
	for i in _models.size():
		if _models[i].path == model.path:
			return i
	return _default_index()


func _default_index() -> int:
	for i in _models.size():
		if _models[i].kind.is_listed_from_runs():
			return i
	return 0 if not _models.is_empty() else -1
