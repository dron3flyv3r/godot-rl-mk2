@tool
@abstract
class_name RLModelAction
extends RLAction
## Something a user does with the model chosen on the Models page: Use for behavior…, Play in current scene, Show in
## FileSystem. The model header shows each in its ActionBar (a button, or the "⋯" menu when in_menu()), ordered by
## order(); a new action is one new class_name file. An action gets the model as the page read it (ModelDetails: its
## list entry, what its file says, what the project held). An action that changes what is on disk emits
## files_changed(), and every page reads again.

const RLModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")


func is_shown(_context: RLEditorContext, _details: RLModelDetails) -> bool:
	return true


func title_for(_context: RLEditorContext, _details: RLModelDetails) -> String:
	return title()


func icon_for(_context: RLEditorContext, _details: RLModelDetails) -> StringName:
	return icon_name()


func is_enabled(_context: RLEditorContext, _details: RLModelDetails) -> bool:
	return true


func tooltip(_context: RLEditorContext, _details: RLModelDetails) -> String:
	return ""


@abstract func activate(context: RLEditorContext, details: RLModelDetails) -> void
