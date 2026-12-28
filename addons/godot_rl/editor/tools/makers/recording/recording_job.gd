@tool
extends RLToolInputMaking
## A game that records what its agents see, followed through the editor's hub: how many steps or whole episodes it has, and the file when it ends. It ends
## with the editor or the plugin, and what it wrote until then stays. Preloaded, no class_name.

const RLEditorHub := preload("res://addons/godot_rl/editor/shell/editor_hub.gd")
const RLTrainingProcess := preload("res://addons/godot_rl/editor/common/training_process.gd")
const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const ModelLaunches := preload("res://addons/godot_rl/editor/common/model_launches.gd")
const LaunchCodes := preload("res://addons/godot_rl/runtime/launch/launch_codes.gd")
const RecordingCodes := preload("res://addons/godot_rl/runtime/launch/recording/recording_codes.gd")
const RLRecordingFile := preload("res://addons/godot_rl/runtime/launch/recording/recording_file.gd")
const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

const TITLE := "Recording %s"
const STARTING := "The game is starting…"
const STOPPING := "Stopping…"
const NOTE := "The tool opens by itself when the recording is done."
const STOP := "Stop and use it"
const STOP_NOW := "Stop now"
const NOT_STARTED := "The game could not be started."
const CRASHED := "The game stopped with an error before anything was recorded (exit code %s)."
const NOT_WRITTEN := "The recording could not be written. Check that the disk is not full and that the runs folder can be written to."
const CUT_SHORT := "The recording is cut short: the disk is full or the runs folder cannot be written to any more. The tool uses the steps that were written."
const CRASHED_LATER := "The game stopped with an error while it recorded (exit code %s). The tool uses the steps that were written."
const FITS_NOBODY := "Nothing was recorded: no agent in the scene has the observations and actions this model was trained with. Choose another scene."
const EMPTY := "Nothing was recorded: no agent made a decision with this model before the game ended."

## The file the game writes.
var path := ""

var _hub: RLEditorHub
var _process: RLTrainingProcess
var _is_asked_to_stop := false


## Starts the game of `request` (ModelLaunches.recording). When it cannot start, the job has failed with the reason.
func start(context: RLEditorContext, request: RLLaunchRequest, is_headless: bool) -> void:
	path = ModelLaunches.file_of(request)
	title = TITLE % request.scene.get_file()
	progress_text = STARTING
	note = NOTE
	stop_text = STOP
	_hub = context.hub
	_hub.launch_failed.connect(fail)
	var is_started := EditorLaunches.start(context, request, is_headless)
	_hub.launch_failed.disconnect(fail)
	if not is_started:
		if state == RLState.WORKING:
			fail(NOT_STARTED)
		return
	_process = _hub.process
	_hub.message_received.connect(_on_message)
	_hub.process_ended.connect(_on_process_ended)
	_hub.tree_exiting.connect(_on_editor_closing)


## Asks the game to end, and ends it when it is asked again: it may hang, or not listen yet.
func stop() -> void:
	if _is_asked_to_stop or not _hub.stop():
		_process.kill()
	_is_asked_to_stop = true
	stop_text = STOP_NOW
	report(fraction, STOPPING)


func output() -> RLProcessOutput:
	return _process.output if _process != null else null


func _on_message(message: RLDebugMessage) -> void:
	var recorded := message as RLRecordingReport
	if recorded != null and not _is_asked_to_stop:
		_report_recorded(recorded)


func _report_recorded(recorded: RLRecordingReport) -> void:
	if recorded.asked_episodes > 0:
		report(float(recorded.whole_episodes) / recorded.asked_episodes, "%s of %s episodes · %s" % [NumberText.grouped(recorded.whole_episodes),
				NumberText.grouped(recorded.asked_episodes), _counted(recorded.steps, "step")])
	else:
		report(float(recorded.steps) / recorded.asked_steps, "%s of %s steps · %s" % [NumberText.grouped(recorded.steps),
				NumberText.grouped(recorded.asked_steps), _counted(recorded.episodes, "episode")])


static func _counted(count: int, what: String) -> String:
	return "%s %s" % [NumberText.grouped(count), what if count == 1 else what + "s"]


func _on_process_ended() -> void:
	if _hub.process != _process:
		return
	_let_go()
	# The game makes the file with its first step. One that was ended by force has not finished it.
	if RLRecordingFile.take(path):
		succeed(path.get_file(), _what_is_missing())
	else:
		fail(_why_nothing_was_recorded())


func _what_is_missing() -> String:
	if _was_said(RecordingCodes.NOT_WRITTEN):
		return CUT_SHORT
	return CRASHED_LATER % RLLauncherStatus.exit_code_text(_process.exit_code()) if _has_crashed() else ""


func _has_crashed() -> bool:
	return _process.exit_code() != 0 and not _is_asked_to_stop


func _why_nothing_was_recorded() -> String:
	var problems := _process.status.problems
	if not problems.is_empty():
		return problems[0].message
	if _has_crashed():
		return CRASHED % RLLauncherStatus.exit_code_text(_process.exit_code())
	if _was_said(RecordingCodes.NOT_WRITTEN):
		return NOT_WRITTEN
	return FITS_NOBODY if _was_said(LaunchCodes.MODEL_FITS_NOBODY) else EMPTY


func _was_said(code: StringName) -> bool:
	return _process.output.text.contains("[%s]" % code)


## Nobody is left to follow it, and a game without a window would go on unseen.
func _on_editor_closing() -> void:
	_let_go()
	_process.kill()
	RLRecordingFile.take(path)


func _let_go() -> void:
	_hub.message_received.disconnect(_on_message)
	_hub.process_ended.disconnect(_on_process_ended)
	_hub.tree_exiting.disconnect(_on_editor_closing)
