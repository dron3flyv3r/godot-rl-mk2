@tool
class_name RLShowRunFolderAction
extends RLRunAction
## "Show in file manager": opens the run's folder in the system's file manager.

## What shows a folder (the operating system's file manager); tests replace it.
var show_folder: Callable = _show_in_file_manager


func title() -> String:
	return "Show in file manager"


func order() -> int:
	return 10


func in_menu() -> bool:
	return true


func activate(_context: RLEditorContext, entry: RunEntry, _anchor: Node) -> void:
	show_folder.call(ProjectSettings.globalize_path(entry.run.path))


func _show_in_file_manager(folder: String) -> void:
	OS.shell_show_in_file_manager(folder, true)
