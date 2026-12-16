@tool
class_name RLGenerateCodeAction
extends RLEditorAction
## Project > Tools > "GodotRL: Generate code": writes the generated files a game project needs (the Inspector leaves
## of its own algorithm and optimizer configs, the leaves of its own leaf templates) when they are missing or stale,
## then lets the editor see them. Needs .NET (the generator is C#).

const CODEGEN := "res://addons/godot_rl/training/Codegen/ProjectCodegen.cs"
const GENERATED := &"codegen.generated"
const STALE := &"codegen.stale"
const PROBLEM := &"codegen.problem"

## The project the files are written into.
var project_root := "res://"


func title() -> String:
	return "Generate code"


func is_available(_context: RLEditorContext) -> bool:
	return ClassDB.class_exists(&"CSharpScript") and ResourceLoader.exists(CODEGEN)


func activate(context: RLEditorContext) -> void:
	var written := generate()
	if not written.is_empty() and context.editor != null:
		context.editor.get_resource_filesystem().scan()


## Writes the stale files; returns their paths (relative to the project). Every problem the generator found is reported.
func generate() -> PackedStringArray:
	var codegen: RefCounted = load(CODEGEN).new()
	var written := PackedStringArray(codegen.call(&"WriteStale", project_root))
	_report(codegen)
	if not written.is_empty():
		RLLog.report(RLDiagnostic.make(RLDiagnostic.Severity.INFO, GENERATED, project_root,
				"Generated %d file(s): %s" % [written.size(), ", ".join(written)]))
	return written


## The generated files that are missing or differ, without writing anything.
func stale_paths() -> PackedStringArray:
	var codegen: RefCounted = load(CODEGEN).new()
	var stale := PackedStringArray(codegen.call(&"StalePaths", project_root))
	_report(codegen)
	return stale


## Before a run: warns once when generated files are stale, naming the action that writes them.
func before_run() -> void:
	var stale := stale_paths()
	if not stale.is_empty():
		RLLog.warn_once(STALE, "GodotRL's generated files are out of date (%s); run Project > Tools > GodotRL: Generate code."
				% ", ".join(stale), project_root)


func _report(codegen: RefCounted) -> void:
	for problem in codegen.call(&"Problems"):
		RLLog.report(RLDiagnostic.make(RLDiagnostic.Severity.WARNING, PROBLEM, project_root, String(problem)))
