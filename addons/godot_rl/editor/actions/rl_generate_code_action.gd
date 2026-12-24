@tool
class_name RLGenerateCodeAction
extends RLEditorAction
## Project > Tools > "GodotRL: Generate code": writes the generated files a game project needs (the Inspector leaves
## of its own algorithm and optimizer configs, the leaves of its own leaf templates) when they are missing or stale,
## then lets the editor see them. Needs .NET (the generator is C#).

const CODEGEN := "res://addons/godot_rl/training/Codegen/ProjectCodegen.cs"
## Info: Generate code wrote the files the message lists.
## Fix: Nothing to fix.
const GENERATED := &"codegen.generated"
## Warning: GodotRL's generated files are out of date with your C# code.
## Fix: Run Project > Tools > GodotRL: Generate code.
const STALE := &"codegen.stale"
## Warning: Generate code found a problem; the message says what.
## Fix: Fix what the message names, then run Project > Tools > GodotRL: Generate code again.
const PROBLEM := &"codegen.problem"

## The project the files are written into.
var project_root := "res://"


func title() -> String:
	return "Generate code"


func is_available(_context: RLEditorContext) -> bool:
	return ClassDB.class_exists(&"CSharpScript") and ResourceLoader.exists(CODEGEN)


func activate(context: RLEditorContext) -> void:
	var written := generate()
	if not written.is_empty():
		context.scan_files()


## Writes the stale files; returns their paths (relative to the project). Every problem the generator found is reported.
func generate() -> PackedStringArray:
	var codegen: RefCounted = load(CODEGEN).new()
	var written := PackedStringArray(codegen.call(&"WriteStale", project_root))
	_report(codegen)
	if not written.is_empty():
		RLLog.report(RLDiagnostic.make(RLDiagnostic.RLSeverity.INFO, GENERATED, project_root,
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
		RLLog.report(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, PROBLEM, project_root, String(problem)))
