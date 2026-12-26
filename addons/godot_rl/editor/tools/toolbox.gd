@tool
extends RefCounted
## The tools there are for one run or model, in the order they are shown, and what is wrong with the classes of tools that were left
## out. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")
const RLToolEntry := preload("res://addons/godot_rl/editor/tools/tool_entry.gd")

var tools: Array[RLToolEntry] = []
var problems: Array[RLDiagnostic] = []


static func of(form: Dictionary) -> RefCounted:
	var toolbox: RefCounted = load("res://addons/godot_rl/editor/tools/toolbox.gd").new()
	for tool_form: Dictionary in form.get(Keys.RLToolbox.TOOLS, []):
		toolbox.tools.append(RLToolEntry.of(tool_form))
	for problem: Dictionary in form.get(Keys.RLToolbox.PROBLEMS, []):
		toolbox.problems.append(RLDiagnostic.from_dict(problem))
	return toolbox


## The tool with the id `id`, or null.
func entry_of(id: String) -> RLToolEntry:
	for entry in tools:
		if entry.id == id:
			return entry
	return null


func charts() -> Array[RLToolEntry]:
	var found: Array[RLToolEntry] = []
	found.assign(tools.filter(func(entry: RLToolEntry) -> bool: return entry.is_chart))
	return found
