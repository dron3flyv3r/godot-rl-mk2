@tool
class_name RLUseModelAction
extends RLExportRunAction
## "Use Model...": the export dialog with "use it for the behavior" ticked: the chosen model goes into the project and
## every agent with the run's behavior plays it.


func title() -> String:
	return "Use Model…"


func order() -> int:
	return 20


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Put a model in the project and set it on the run's behavior." if is_enabled(context, run) else "The run has saved no model yet."


func activate(context: RLEditorContext, run: RunFolder, anchor: Node) -> void:
	open_dialog(context, run, anchor, true)
