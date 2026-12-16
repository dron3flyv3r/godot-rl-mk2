@tool
class_name RLUseModelAction
extends RLExportRunAction
## "Use Model...": the Export dialog with "use it for a behavior" ticked: the chosen model goes into the project and every
## agent with the behavior plays it.


func title() -> String:
	return "Use Model…"


func order() -> int:
	return 20


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Put a model in the project and set it on a behavior." if is_enabled(context, run) else "The run has saved no model yet."


func activate(context: RLEditorContext, run: RunFolder, _anchor: Node) -> void:
	open_dialog(context, run).use_for_behavior()
