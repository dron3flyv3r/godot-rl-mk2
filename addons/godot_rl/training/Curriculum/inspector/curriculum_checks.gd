@tool
extends RefCounted
## What the core says about an RLCurriculum before a run: the parameter script, each lesson's values against their
## parameters' ranges, the goals. The core reads it (C#, reached by script path); an editor without .NET has nothing to say.
## Preloaded, no class_name.

const ConfigChecks := preload("res://addons/godot_rl/editor/inspectors/support/config_checks.gd")

const INSPECTION := "res://addons/godot_rl/training/Curriculum/CurriculumInspection.cs"
const CHECK := &"Problems"

static var _inspection: Object


## The problems of the curriculum, as a run would report them.
static func problems_of(curriculum: RLCurriculum) -> Array[RLDiagnostic]:
	if not ConfigChecks.available() or curriculum == null:
		return []
	if _inspection == null:
		_inspection = load(INSPECTION).new()
	return ConfigChecks.diagnostics_of(_inspection.call(CHECK, curriculum))
