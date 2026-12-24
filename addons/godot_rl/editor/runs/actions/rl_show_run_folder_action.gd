@tool
class_name RLShowRunFolderAction
extends RLRunAction
## "Show in file manager": opens the run's folder in the system's file manager.


func title() -> String:
	return "Show in file manager"


func order() -> int:
	return 10


func in_menu() -> bool:
	return true


func activate(context: RLEditorContext, entry: RLRunEntry) -> void:
	context.show_in_file_manager(entry.run.path)
