extends SceneTree
## Exports a preset without .NET from the command line, for a build server:
##   godot-mono --headless --path . --script res://addons/godot_rl/editor/export/export_cli.gd -- <preset> [--debug] [--godot=<standard Godot>]
## Prints what the export dialog would say. Exits with 1 when the game was not exported. Build the C# project first.

const StandardGodot := preload("res://addons/godot_rl/editor/export/standard_godot.gd")
const GODOT_OPTION := "--godot="
const DEBUG_OPTION := "--debug"
const USAGE := "Usage: godot-mono --headless --path . --script res://addons/godot_rl/editor/export/export_cli.gd -- <preset> [--debug] [--godot=<path>]"


func _initialize() -> void:
	quit(await _run(OS.get_cmdline_user_args()))


func _run(arguments: PackedStringArray) -> int:
	var job := RLExportJob.new()
	var wanted := ""
	var chosen := ""
	for argument in arguments:
		if argument.begins_with(GODOT_OPTION):
			chosen = argument.trim_prefix(GODOT_OPTION)
		elif argument == DEBUG_OPTION:
			job.debug = true
		else:
			wanted = argument
	var presets := RLExportPreset.read_all(FileAccess.get_file_as_string(RLExportPreset.FILE))
	for preset in presets:
		if preset.name == wanted:
			job.preset = preset
	if job.preset == null:
		return _fail("%s\nPresets: %s" % [USAGE, ", ".join(presets.map(func(preset: RLExportPreset) -> String: return preset.name))])
	job.godot = StandardGodot.find(chosen)
	if job.godot.is_empty():
		return _fail("The standard Godot %s was not found. Name it with %s<path>." % [StandardGodot.needed_version(), GODOT_OPTION])
	var report := job.inspect()
	for entry in report:
		print("%s: %s" % [RLDiagnostic.RLSeverity.find_key(entry.severity), entry.format()])
	if RLExportJob.has_error(report):
		return 1
	var problems: Array[RLDiagnostic] = []
	job.ended.connect(func(found: Array[RLDiagnostic]) -> void: problems.assign(found))
	job.start()
	while job.is_running():
		await process_frame
		job.poll()
	if not problems.is_empty():
		return _fail("%s\n%s" % [job.output().text, problems[0].format()])
	print("Exported %s to %s" % [job.preset.name, job.target()])
	return 0


func _fail(message: String) -> int:
	printerr(message)
	return 1
