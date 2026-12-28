@tool
extends RefCounted
## The run a model is from. A run the user named writes its name into its models; a model of another run is known by the run's folder, as long
## as it is still in it. Preloaded, no class_name.

## The metadata key of the run's name (GodotRL.Training.Session.ModelOrigin.Run; a test compares them).
const ORIGIN_RUN := "origin_run"
## The file every behavior's folder of a run has (GodotRL.Training.Session.RunFolder.RunJson; a test compares them).
const RUN_JSON := "run.json"


## Empty when nothing says so. `path` is where the model with `metadata` was read from.
static func name_of(metadata: Dictionary, path: String) -> String:
	return String(metadata.get(ORIGIN_RUN, _folder_name(path)))


## The run's folder holds a folder for each behavior, and that one the models.
static func _folder_name(path: String) -> String:
	var behavior_folder := path.get_base_dir()
	return behavior_folder.get_base_dir().get_file() if FileAccess.file_exists(behavior_folder.path_join(RUN_JSON)) else ""
