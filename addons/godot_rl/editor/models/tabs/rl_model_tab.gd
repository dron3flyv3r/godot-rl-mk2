@tool
@abstract
class_name RLModelTab
extends RLTabView
## A tab of the model view on the Models page (Details, Network, Tools): one way of looking at the selected model. The
## view makes every RLModelTab it finds (one new class_name file adds a tab), orders them by order(), lists a tab only
## while is_relevant() holds, and hands it the model (show) whenever another is selected. context.show_model(path, tab,
## target) opens a tab at a target of its own (focus).

const RLModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")


@abstract func build(context: RLEditorContext) -> Control


## False while the tab has nothing to show for `details`: its tab is hidden.
func is_relevant(_details: RLModelDetails) -> bool:
	return true


## Another model was selected: show `details`.
@abstract func show(details: RLModelDetails) -> void
