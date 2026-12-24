@tool
class_name RLAlgorithmConfigCheck
extends RLInspectionCheck
## An algorithm or optimizer config's values, as a run would check them: a value outside its range, a batch larger than
## the rollout, an empty slot. The core does the checking (C#); an editor without .NET has nothing to say.

const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const ConfigChecks := preload("res://addons/godot_rl/editor/inspectors/support/config_checks.gd")


func handles(object: Object) -> bool:
	return object is Resource and (ScriptFamily.includes(object, RLContract.RLCSharpClasses.ALGORITHM_CONFIG) or ScriptFamily.includes(object, RLContract.RLCSharpClasses.OPTIMIZER_CONFIG))


func problems(object: Object, _context: RLEditorContext) -> Array[RLDiagnostic]:
	return ConfigChecks.problems_of(object as Resource)
