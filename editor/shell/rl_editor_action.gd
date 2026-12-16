@tool
@abstract
class_name RLEditorAction
extends RLEditorView
## A command in the editor's Project > Tools menu ("GodotRL: Generate code"), and a check before the project runs.


@abstract func activate(context: RLEditorContext) -> void


## Called each time the editor is about to run the project (a check that warns, never a long job).
func before_run() -> void:
	pass
