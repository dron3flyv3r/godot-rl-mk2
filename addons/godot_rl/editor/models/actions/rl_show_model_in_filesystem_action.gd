@tool
class_name RLShowModelInFileSystemAction
extends RLModelAction
## "Show in FileSystem": selects the chosen model's file in the editor's FileSystem dock. Only a model in the project is
## there.


func title() -> String:
	return "Show in FileSystem"


func order() -> int:
	return 90


func in_menu() -> bool:
	return true


func is_enabled(context: RLEditorContext, details: RLModelDetails) -> bool:
	return details.entry.is_in_project() and context.has_filesystem_dock()


func tooltip(context: RLEditorContext, details: RLModelDetails) -> String:
	if not details.entry.is_in_project():
		return "The model is not in the project."
	return "" if context.has_filesystem_dock() else "This editor has no FileSystem dock."


func activate(context: RLEditorContext, details: RLModelDetails) -> void:
	context.show_in_filesystem(details.entry.path)
