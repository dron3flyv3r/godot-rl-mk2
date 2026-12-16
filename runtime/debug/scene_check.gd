@tool
extends RefCounted
## The scene check a preflight runs: while the scene steps with random actions it collects every diagnostic GodotRL
## reports (RLLog listeners), and looks at what each agent gives the policy: values outside their key's declared
## range (they are clamped), values or rewards that are not finite. At the end it adds the Academy's own problems
## and makes the RLSceneCheckReport. Preloaded, no class_name.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

const OUT_OF_RANGE := &"observation.out_of_range"
const OBSERVATION_NOT_FINITE := &"observation.not_finite"
const REWARD_NOT_FINITE := &"reward.not_finite"
const NO_AGENTS := &"scene.no_agents"

var ticks := 0
var steps := 0
var _agents := {}
## "code|path" -> true, so each problem is listed once.
var _seen := {}
var _diagnostics: Array[RLDiagnostic] = []


func start() -> void:
	RLLog.add_listener(_add)


func stop() -> void:
	RLLog.remove_listener(_add)


## After every physics tick: each agent's last step and observation.
func observe(agents: Array[Node]) -> void:
	ticks += 1
	for agent in agents:
		var core: RefCounted = agent.call(Contract.Agent.CORE)
		var writer: RLObservationWriter = core.observation_writer()
		writer.inspect = true
		_agents[agent.get_path()] = true
		if core.closed_step:
			steps += 1
			if not is_finite(core.close_reward):
				_add(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, REWARD_NOT_FINITE, str(agent.get_path()),
						"A step's reward is %s." % core.close_reward))
		_check_values(agent, writer)


## Every value of the row, its sensors' and its tensors' included, against the range it is read with.
func _check_values(agent: Node, writer: RLObservationWriter) -> void:
	for i in writer.raw_values.size():
		var value_name := writer.names[i] if i < writer.names.size() else str(i)
		_check_value(agent, value_name, writer.raw_values[i], writer.raw_low[i], writer.raw_high[i])
	var offset := 0
	for i in writer.tensor_keys.size():
		var key: RLObservationKey = writer.tensor_keys[i]
		var tensor_name := writer.tensor_names[i] if i < writer.tensor_names.size() else String(key.name)
		for j in key.size:
			if offset + j < writer.raw_tensor_values.size():
				_check_value(agent, tensor_name, writer.raw_tensor_values[offset + j], key.low, key.high)
		offset += key.size


func _check_value(agent: Node, value_name: String, value: float, low: float, high: float) -> void:
	var path := "%s:%s" % [agent.get_path(), value_name]
	if not is_finite(value):
		_add(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, OBSERVATION_NOT_FINITE, path,
				"The observation '%s' is %s." % [value_name, value]))
	elif value < low or value > high:
		_add(RLDiagnostic.make(RLDiagnostic.Severity.WARNING, OUT_OF_RANGE, path,
				"The observation '%s' was %s, outside its range %s..%s; the policy sees it clamped." % [value_name, value, low, high]))


## The report: everything collected, then the Academy's problems (status: academy_status.gd, may be null).
func finish(status: RefCounted, scene: String) -> RLSceneCheckReport:
	stop()
	var report := RLSceneCheckReport.new()
	report.scene = scene
	report.ticks = ticks
	report.agents = _agents.size()
	report.steps = steps
	if status != null:
		for diagnostic in status.diagnostics:
			_add(diagnostic)
		for session in status.sessions:
			report.behaviors.append(session.behavior)
	if _agents.is_empty():
		_add(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, NO_AGENTS, scene, "No agent took part in the scene check."))
	report.diagnostics = _diagnostics.duplicate()
	report.passed = report.error_count() == 0
	return report


func _add(diagnostic: RLDiagnostic) -> void:
	var key := "%s|%s" % [diagnostic.code, diagnostic.path]
	if _seen.has(key):
		return
	_seen[key] = true
	_diagnostics.append(diagnostic)
