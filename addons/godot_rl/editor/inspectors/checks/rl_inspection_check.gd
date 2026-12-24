@tool
@abstract
class_name RLInspectionCheck
extends RefCounted
## A check the Inspector runs on an object it lists, before anything trains: what is wrong with its values (a value out of
## its range, a setting that is ignored, something that would stop the run). One subclass per kind of object, found by
## class, so a new kind of object is checked by a new file. The problems show in the checks box at the top of the Inspector.


## True for the objects this check looks at.
@abstract func handles(object: Object) -> bool


## What is wrong with `object` (nothing: an empty array). Called whenever the Inspector lists the object, so it is cheap.
@abstract func problems(object: Object, context: RLEditorContext) -> Array[RLDiagnostic]


static func problem(severity: RLDiagnostic.RLSeverity, code: StringName, path: String, message: String) -> RLDiagnostic:
	return RLDiagnostic.make(severity, code, path, message)
