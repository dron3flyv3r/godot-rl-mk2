@tool
class_name RLExportJob
extends RefCounted
## One export of a game without .NET: standard Godot exports a copy of the project in which the export rules (RLExportRule)
## have taken the place of what needs .NET. Set `preset` and `godot`, read inspect(), then start() and call poll() every
## frame until is_running() is false.

const RLExportCopy := preload("res://addons/godot_rl/editor/export/export_copy.gd")
const RLPipedProcess := preload("res://addons/godot_rl/editor/common/piped_process.gd")
const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")
const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
## Error: The preset does not say where the exported game goes.
## Fix: Set the Export Path of the preset in Project > Export.
const NO_PATH := &"game_export.no_path"
## Error: A file could not be copied to the folder the export is made from.
## Fix: Check that the disk is not full and that the file can be read, then export again.
const COPY_FAILED := &"game_export.copy_failed"
## Error: The standard Godot could not be started.
## Fix: Choose the standard Godot of this editor's version in the export dialog.
const NOT_STARTED := &"game_export.not_started"
## Error: Godot could not export the preset.
## Fix: Read the error in the output, fix it, and export again.
const GODOT_FAILED := &"game_export.godot_failed"
## Holds the passwords of an Android or macOS preset. It is in the copy only while Godot exports.
const CREDENTIALS := ".godot/export_credentials.cfg"

enum RLStep { NOTHING, COPY, EXPORT }

## The job went on to another step.
signal step_changed()
## The job has ended: with no problem the game is at target(). Not emitted after cancel().
signal ended(problems: Array[RLDiagnostic])

var preset: RLExportPreset
var debug := false
## The standard Godot that exports (standard_godot.gd finds it).
var godot := ""
var project_root := "res://"
## Where the copy is kept between exports.
var home := ""
var step := RLStep.NOTHING
var _contents: RLExportContents
var _copy: RLExportCopy
var _task := -1
var _copy_failed_at := ""
var _process := RLPipedProcess.new()


func _init() -> void:
	_process.ended.connect(_on_godot_ended)


## Prepares the export: every rule looks at the project as it is on disk now. Returns what the user should know; with an
## error among it the job does not start.
func inspect() -> Array[RLDiagnostic]:
	var report: Array[RLDiagnostic] = []
	_contents = RLExportContents.read(project_root, preset)
	for rule: Script in GlobalClasses.of_kind(RLExportRule):
		(rule.new() as RLExportRule).apply(_contents, report)
	if target().is_empty():
		report.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NO_PATH, "", "The preset %s has no export path." % preset.name))
	report.sort_custom(func(a: RLDiagnostic, b: RLDiagnostic) -> bool:
		return a.severity > b.severity or a.severity == b.severity and a.path < b.path)
	return report


static func has_error(report: Array[RLDiagnostic]) -> bool:
	return report.any(func(entry: RLDiagnostic) -> bool: return entry.severity == RLDiagnostic.RLSeverity.ERROR)


## Where the exported game goes, as an absolute path.
func target() -> String:
	return preset.target(project_root)


## Starts the export that inspect() prepared.
func start() -> void:
	_copy = RLExportCopy.new(home if not home.is_empty() else RLExportCopy.home_of(project_root))
	_copy_failed_at = ""
	_task = WorkerThreadPool.add_task(func() -> void: _copy_failed_at = _copy.sync(_contents))
	_go_to(RLStep.COPY)


func is_running() -> bool:
	return step != RLStep.NOTHING


func poll() -> void:
	match step:
		RLStep.COPY:
			if WorkerThreadPool.is_task_completed(_task):
				_finish_copying()
				_export()
		RLStep.EXPORT:
			_process.poll()


## Stops the export. The copy stays, so the next one is quick.
func cancel() -> void:
	match step:
		RLStep.COPY:
			_copy.cancel()
			_finish_copying()
		RLStep.EXPORT:
			_process.kill()
			_clean_up()
	_go_to(RLStep.NOTHING)


## How many files the last export copied again.
func copied_files() -> int:
	return _copy.changed.size() if _copy != null and step != RLStep.COPY else 0


## What Godot printed while it exported.
func output() -> RLProcessOutput:
	return _process.output


func _finish_copying() -> void:
	WorkerThreadPool.wait_for_task_completion(_task)
	_task = -1


func _export() -> void:
	if not _copy_failed_at.is_empty():
		_end(COPY_FAILED, _copy_failed_at, "The file could not be copied to %s." % _copy.folder)
		return
	DirAccess.make_dir_recursive_absolute(target().get_base_dir())
	var credentials := project_root.path_join(CREDENTIALS)
	if FileAccess.file_exists(credentials):
		DirAccess.make_dir_recursive_absolute(_credentials_copy().get_base_dir())
		DirAccess.copy_absolute(credentials, _credentials_copy(), FileAccess.UNIX_READ_OWNER | FileAccess.UNIX_WRITE_OWNER)
	if not _process.start(godot, arguments()):
		_clean_up()
		_end(NOT_STARTED, godot, "The standard Godot could not be started.")
		return
	_go_to(RLStep.EXPORT)


## The command line of the Godot that exports.
func arguments() -> PackedStringArray:
	return ["--headless", "--path", _copy.folder, "--export-debug" if debug else "--export-release", preset.name, target()]


func _on_godot_ended() -> void:
	_clean_up()
	if _process.exit_code() == 0 and FileAccess.file_exists(target()):
		_end()
	else:
		_end(GODOT_FAILED, "", "Godot could not export %s (exit code %d)." % [preset.name, _process.exit_code()])


func _clean_up() -> void:
	_process.close()
	if FileAccess.file_exists(_credentials_copy()):
		DirAccess.remove_absolute(_credentials_copy())


func _credentials_copy() -> String:
	return _copy.folder.path_join(CREDENTIALS)


func _end(code := &"", path := "", message := "") -> void:
	var problems: Array[RLDiagnostic] = []
	if not code.is_empty():
		problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, path, message))
	_go_to(RLStep.NOTHING)
	ended.emit(problems)


func _go_to(next: RLStep) -> void:
	step = next
	step_changed.emit()
