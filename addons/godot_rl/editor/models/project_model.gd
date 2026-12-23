@tool
extends RefCounted
## A model file of the project as a resource, also right after it was copied there. Preloaded, no class_name.

const IMPORT_EXTENSION := ".import"


## The imported model when the file has been imported, else the one read from the file; null with `problems` when it cannot be read.
static func at(path: String, problems: Array[RLDiagnostic]) -> RLModel:
	if FileAccess.file_exists(path + IMPORT_EXTENSION):
		var imported := ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_REPLACE) as RLModel
		if imported != null:
			return imported
	var model := RLModel.load_file(path, problems)
	if model != null:
		model.take_over_path(path)
	return model
