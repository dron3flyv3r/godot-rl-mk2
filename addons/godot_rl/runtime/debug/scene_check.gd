@tool
extends RefCounted
## The scene check a preflight runs: while the scene steps with random actions it collects every diagnostic GodotRL
## reports (RLLog listeners) and hands each agent, after every physics tick, to the check's rules (RLSceneCheckRule,
## found by class: a new check is one file). At the end each rule adds what it found, then the Academy's own
## problems, and the check makes the RLSceneCheckReport. A diagnostic the launch's mode causes on purpose
## (RLLaunchMode.expected_codes()) is left out. Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const SceneCheckRules := preload("res://addons/godot_rl/runtime/debug/scene_check_rules.gd")

## Error: The scene check ran, but no agent took part.
## Fix: Add agents (a node that extends RLAgent, RLAgent2D or RLAgent3D, with a behavior) to the scene, and check that
## they are not freed before the check starts.
const NO_AGENTS := &"scene.no_agents"

var ticks := 0
## Steps the agents closed.
var steps := 0
var rules: Array[RLSceneCheckRule] = []
var _agents := {}
## "code|path" -> true, so each problem is listed once.
var _seen := {}
var _diagnostics: Array[RLDiagnostic] = []
var _expected: Array[StringName] = []


## `mode`: the launch's mode, whose expected codes the check leaves out (null: none).
func _init(mode: RLLaunchMode = null) -> void:
	if mode != null:
		_expected = mode.expected_codes()


func start() -> void:
	rules = SceneCheckRules.create_all()
	RLLog.add_listener(add)


func stop() -> void:
	RLLog.remove_listener(add)


## After every physics tick: each agent through every rule.
func observe(agents: Array[Node]) -> void:
	ticks += 1
	for agent in agents:
		var core: RefCounted = agent.call(RLContract.RLAgentContract.CORE)
		var writer: RLObservationWriter = core.observation_writer()
		writer.inspect = true
		_agents[agent.get_path()] = true
		if core.closed_step:
			steps += 1
		for rule in rules:
			rule.observe_agent(agent, core, writer, self)


## The report: what the rules found, then the Academy's problems (status: academy_status.gd, may be null).
func finish(status: RefCounted, scene: String) -> RLSceneCheckReport:
	stop()
	var report := RLSceneCheckReport.new()
	report.scene = scene
	report.ticks = ticks
	report.agents = _agents.size()
	report.steps = steps
	for rule in rules:
		rule.finish(status, self)
	if status != null:
		for diagnostic in status.diagnostics:
			add(diagnostic)
		for session in status.sessions:
			report.behaviors.append(session.behavior)
	if _agents.is_empty():
		add(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NO_AGENTS, scene, "No agent took part in the scene check."))
	report.diagnostics = _diagnostics.duplicate()
	report.passed = report.error_count() == 0
	return report


## Adds a finding; one per code and path, none the mode expects.
func add(diagnostic: RLDiagnostic) -> void:
	if _expected.has(diagnostic.code):
		return
	var key := "%s|%s" % [diagnostic.code, diagnostic.path]
	if _seen.has(key):
		return
	_seen[key] = true
	_diagnostics.append(diagnostic)
