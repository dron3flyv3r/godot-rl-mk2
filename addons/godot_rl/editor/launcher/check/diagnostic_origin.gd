@tool
extends RefCounted
## Where a scene check's diagnostic came from, as the dialog tells it: the node it names, from the scene's root, and the
## value on that node when the path names one ("TrainDiscrete/Arenas/Agent · to_wall"); a behavior or scene path as it is; the
## scene itself when it names nothing. Preloaded, no class_name.

const VALUE_SEPARATOR := ":"
const LAUNCHER_PREFIX := "/root/RLLauncher/"
const ROOT_PREFIX := "/root/"
const WHOLE_SCENE := "the scene"


static func describe(diagnostic: RLDiagnostic) -> String:
	if diagnostic.path.is_empty():
		return WHOLE_SCENE
	if not diagnostic.path.begins_with(ROOT_PREFIX):
		return diagnostic.path
	var shown := node_path_of(diagnostic).trim_prefix(LAUNCHER_PREFIX).trim_prefix(ROOT_PREFIX)
	var value := value_of(diagnostic)
	return shown if value.is_empty() else "%s · %s" % [shown, value]


## The node path in the diagnostic's path (before the value's name); empty when the path is not a node's.
static func node_path_of(diagnostic: RLDiagnostic) -> String:
	if not diagnostic.path.begins_with(ROOT_PREFIX):
		return ""
	return diagnostic.path.get_slice(VALUE_SEPARATOR, 0)


## The value's name after the node path, or empty.
static func value_of(diagnostic: RLDiagnostic) -> String:
	var at := diagnostic.path.find(VALUE_SEPARATOR)
	return diagnostic.path.substr(at + 1) if at >= 0 else ""
