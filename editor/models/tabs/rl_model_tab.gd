@tool
@abstract
class_name RLModelTab
extends RLEditorView
## A tab of the model view on the Models page (Details; Analyze later): one way of looking at the selected model. The
## view makes every RLModelTab it finds (one new class_name file adds a tab), orders them by order(), shows a tab only
## while is_relevant() holds, and hands it the model whenever another is selected.

const ModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")


@abstract func build(context: RLEditorContext) -> Control


## False while the tab has nothing to show for `details`: its tab is hidden.
func is_relevant(_details: ModelDetails) -> bool:
	return true


## Another model was selected (null: none, or its file could not be read).
@abstract func show_model(details: ModelDetails) -> void


func shown() -> void:
	pass


func hidden() -> void:
	pass
