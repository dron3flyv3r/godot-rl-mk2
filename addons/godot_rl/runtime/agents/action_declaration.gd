@tool
extends RefCounted
## The action branches an agent's RLActionSet member declares, read without running the game: in the editor through a
## runnable copy of the agent's script (runtime/io/runnable_scripts.gd), as its observations are declared. The editor
## traces a behavior's network with them. Preloaded, no class_name.

const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")
const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")


## How C# reaches this script and reads its answer. Mirrors GodotRL.Bridge.DeclaredActions.Keys.
class RLKeys:
	const SCRIPT := "res://addons/godot_rl/runtime/agents/action_declaration.gd"
	const OF_AGENT := "of_agent"
	## An agent whose actions could not be read: {code, path, message}.
	const PROBLEM := "problem"
	const CODE := "code"
	const PATH := "path"
	const MESSAGE := "message"


## {SpecKeys.RLActionBranchKeys.BRANCHES: the branches agent_runtime.action_spec() gives}, {RLKeys.PROBLEM: why the action set
## is wrong}, or {} when the agent's script does not compile.
static func of_agent(agent: Node) -> Dictionary:
	var live := RunnableScripts.live(agent)
	if live == null:
		return {}
	var answer := _declared(live)
	RunnableScripts.release(live, agent)
	return answer


static func _declared(agent: Node) -> Dictionary:
	var member := RLSchema.find_member(agent, RLActionSet)
	if member.diagnostic != null:
		return _problem(member.diagnostic.code, member.diagnostic.path, member.diagnostic.message)
	var actions: RLActionSet = agent.get(member.property)
	var schema := actions.schema()
	for diagnostic in schema.diagnostics:
		if diagnostic.severity == RLDiagnostic.RLSeverity.ERROR:
			return _problem(diagnostic.code, diagnostic.path, diagnostic.message)
	return {SpecKeys.RLActionBranchKeys.BRANCHES: schema.branches()}


static func _problem(code: StringName, path: String, message: String) -> Dictionary:
	return {RLKeys.PROBLEM: {RLKeys.CODE: String(code), RLKeys.PATH: path, RLKeys.MESSAGE: message}}
