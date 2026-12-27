# docs: internal
class_name RLGameLink
extends Node
## The game's side of the status channel to the editor. It says hello, sends every periodic report when it is due
## (debug_messages.gd finds them), applies the commands that arrive, and carries out what they ask: pause, step
## once, pause after a reward, end an agent's episode, inspect an agent, stop or checkpoint training. In a
## preflight it runs the scene check. Made with the first agent when a debugger is connected (ensure()), or by
## the launcher. It keeps running while the game is paused (a run stopped while paused still ends), and ticks after
## every agent. Commands are applied between frames (a debugger may deliver them in the middle of a physics tick).

const DebugMessages := preload("res://addons/godot_rl/runtime/debug/debug_messages.gd")
const EngineDebuggerChannel := preload("res://addons/godot_rl/runtime/debug/engine_debugger_channel.gd")
const AgentWatch := preload("res://addons/godot_rl/runtime/debug/agent_watch.gd")
const RLSceneCheck := preload("res://addons/godot_rl/runtime/debug/scene_check.gd")
const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")
const AcademyContract := preload("res://addons/godot_rl/runtime/training/academy_contract.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

## The run ended (every session finished, or a stop without an Academy); the last reports were sent.
## `check` is the scene check of a preflight, else null.
signal run_ended(check: RLSceneCheckReport)
signal command_received(command: RLDebugCommand)

## The link of this process, once made.
static var current: RLGameLink

## The channel to the editor; set before the link enters the tree to use another than the debugger's.
var channel: RefCounted
## The launch request that started this game (runtime/launch/launch_request.gd), or null.
var launch: RLLaunchRequest
var watch := AgentWatch.new()
## The reward sources (names) whose reward in a step pauses the game; empty: none (RLPauseOnRewardCommand).
var pause_sources := PackedStringArray()
var check: RLSceneCheck

var _academy: RLAcademy
## The agents' version at the last search for an Academy; the tree is searched again only when agents changed.
var _searched_version := -1
var _reports: Array[RLDebugReport] = []
var _due: PackedInt64Array = []
var _pause_after := 0
var _commands: Array[RLDebugCommand] = []
var _ended := false


## Makes the link of this process under `root` when there is none and a debugger is connected.
static func ensure(root: Node) -> RLGameLink:
	if is_instance_valid(current):
		return current
	if not EngineDebugger.is_active():
		return null
	var link := RLGameLink.new()
	root.add_child.call_deferred(link)
	return link


## The launch `node` runs in: that of the launcher above it; null when nobody launched its scene.
static func launch_of(node: Node) -> RLLaunchRequest:
	if not is_instance_valid(current) or current.launch == null or not current.is_inside_tree():
		return null
	return current.launch if current.get_parent().is_ancestor_of(node) else null


func _init() -> void:
	name = &"RLGameLink"
	process_mode = Node.PROCESS_MODE_ALWAYS
	process_physics_priority = AgentStepper.PRIORITY + 1
	current = self


func _enter_tree() -> void:
	current = self


func _ready() -> void:
	if channel == null:
		var debugger := EngineDebuggerChannel.new()
		debugger.open()
		channel = debugger
	channel.received.connect(_on_received)
	for script in DebugMessages.periodic():
		_reports.append(script.new())
	_due.resize(_reports.size())
	if launch != null and launch.mode.is_check():
		check = RLSceneCheck.new(launch.mode)
		check.start()
	_say_hello.call_deferred()


## After the frame the link joined in, so the scene added with it is there.
func _say_hello() -> void:
	var hello := RLHelloReport.new()
	hello.collect(self)
	send(hello)


func _exit_tree() -> void:
	if check != null:
		check.stop()
	if current == self:
		current = null
	if channel != null:
		channel.close()


func send(report: RLDebugReport) -> bool:
	return channel != null and channel.send(report)


## The Academy of the running game, or null.
func academy() -> RLAcademy:
	if is_instance_valid(_academy) and _academy.is_inside_tree():
		return _academy
	if _searched_version == agents_version():
		return null
	_searched_version = agents_version()
	_academy = _find_academy(get_tree().root)
	return _academy


## Every agent of the game, in stepper order.
func agents() -> Array[Node]:
	var found: Array[Node] = []
	var stepper := AgentStepper.current()
	if stepper == null:
		return found
	for agent in stepper.agents():
		if agent != null:
			found.append(agent)
	return found


## Changes whenever an agent comes or goes.
func agents_version() -> int:
	var stepper := AgentStepper.current()
	return stepper.version() if stepper != null else 0


func send_agent_list() -> void:
	var report := RLAgentListReport.new()
	report.fill(self)
	send(report)


func inspect(path: NodePath) -> void:
	watch.inspect(get_node_or_null(path) if not path.is_empty() else null)


func end_episode(path: NodePath) -> void:
	var agent := get_node_or_null(path)
	if agent != null and agent.has_method(RLContract.RLAgentContract.CORE):
		agent.call(RLContract.RLAgentContract.CORE).interrupt()


func set_paused(paused: bool) -> void:
	_pause_after = 0
	get_tree().paused = paused


## Runs one physics tick, then pauses.
func step_once() -> void:
	_pause_after = 1
	get_tree().paused = false


func set_time_scale(scale: float) -> void:
	var found := academy()
	if found != null:
		found.set_time_scale(scale)
	else:
		Engine.time_scale = scale


func request_checkpoint() -> void:
	var found := academy()
	if found != null:
		found.request_checkpoint()


## Ends training (each session writes its model and a checkpoint); without an Academy the run ends now.
func stop() -> void:
	var found := academy()
	if found != null and found.engine() != null:
		found.stop_training()
	else:
		_end_run()


func _process(_delta: float) -> void:
	while not _commands.is_empty():
		var command: RLDebugCommand = _commands.pop_front()
		command_received.emit(command)
		command.apply(self)
	var now := Time.get_ticks_msec()
	for i in _reports.size():
		if now < _due[i]:
			continue
		_due[i] = now + _reports[i].every_msec()
		if _reports[i].collect(self):
			send(_reports[i])
	if not _ended and _run_finished():
		_end_run()


func _physics_process(_delta: float) -> void:
	if get_tree().paused:
		return
	watch.observe()
	if check != null:
		check.observe(agents())
	if _pause_after > 0:
		_pause_after -= 1
		if _pause_after == 0:
			get_tree().paused = true
	if not pause_sources.is_empty() and watch.rewarded_by(pause_sources):
		get_tree().paused = true


func _run_finished() -> bool:
	var found := academy()
	return found != null and found.engine() != null and found.engine().call(AcademyContract.IS_FINISHED)


## Sends the last status (and the scene check of a preflight), then tells the launcher.
func _end_run() -> void:
	if _ended:
		return
	_ended = true
	var status := RLTrainingStatusReport.new()
	if status.collect(self):
		send(status)
	var report: RLSceneCheckReport = null
	if check != null:
		var found := academy()
		var main := get_tree().current_scene
		report = check.finish(found.status() if found != null else null,
				launch.scene if launch != null else (main.scene_file_path if main != null else ""))
		send(report)
	run_ended.emit(report)


func _on_received(message: RLDebugMessage) -> void:
	if message is RLDebugCommand:
		_commands.append(message)


static func _find_academy(node: Node) -> RLAcademy:
	if node is RLAcademy:
		return node
	for child in node.get_children():
		var found := _find_academy(child)
		if found != null:
			return found
	return null
