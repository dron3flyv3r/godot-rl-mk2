class_name RL
extends RefCounted
## GDScript entry points for game code; the same facade as C#'s RL. Each call finds the node's agent
## (the node itself or its nearest agent ancestor) and goes through its _rl_core(), so it works for
## agents of both languages. A call on a node without an agent does nothing and warns once (rl.no_agent).

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const SeedSequence := preload("res://addons/godot_rl/runtime/seed_sequence.gd")

## What a process of a training run does. LOCAL trains in one process. With workers, LEARNER trains and shows the game,
## WORKER only runs it, and CALIBRATE is a short trial worker of Auto. NONE means there is no Academy.
##
## Mirrors GodotRL.Distributed.ProcessRole.
enum ProcessRole { NONE, LOCAL, LEARNER, WORKER, CALIBRATE }
## How an episode ended. NONE: nobody said. DRAW: the match had no winner.
##
## Mirrors GodotRL.Training.EpisodeResult.
enum EpisodeResult { NONE, SUCCESS, FAILURE, DRAW }

## rng_for met a node or ancestor with an engine-made name ("@Node2D@12"); its stream key uses the sibling index instead.
const AUTO_NAMED_NODE := &"rl.auto_named_node"

## A call such as add_reward() got a node without an agent, so it did nothing.
const NO_AGENT := &"rl.no_agent"


## Pays a reward to the node's agent: the node itself, the agent above it, or the agent directly under the body. A
## negative amount is a penalty. Without a source it is unlabeled.
static func add_reward(node: Node, amount: float, source: RLRewardSource = null) -> void:
	var core := _core_for(node, "RL.add_reward()")
	if core != null:
		core.add_reward(amount, source)


## Ends the episode of the node's agent at the end of this physics tick.
static func end_episode(node: Node, result: EpisodeResult = EpisodeResult.NONE) -> void:
	var core := _core_for(node, "RL.end_episode()")
	if core != null:
		core.end_episode(result)


## Cuts the episode of the node's agent short, for a time limit or a restart: training knows it could have gone on.
static func interrupt(node: Node) -> void:
	var core := _core_for(node, "RL.interrupt()")
	if core != null:
		core.interrupt()


## The node's agent leaves the match: no decisions, no rewards, and nobody waits for it.
static func sit_out(node: Node) -> void:
	var core := _core_for(node, "RL.sit_out()")
	if core != null:
		core.sit_out()


## The node's agent comes into the running match with a new episode.
static func join_match(node: Node) -> void:
	var core := _core_for(node, "RL.join_match()")
	if core != null:
		core.join_match()


## Ends the episode of the node's agent, and `other` joins the match in its place, for a player that changes role.
static func hand_over_to(node: Node, other: Node, result: EpisodeResult = EpisodeResult.NONE) -> void:
	var core := _core_for(node, "RL.hand_over_to()")
	if core != null:
		core.hand_over_to(other, result)


## The node's agent decides in the next physics tick. With **Decision Mode** set to **On Request** it decides only then.
static func request_decision(node: Node) -> void:
	var core := _core_for(node, "RL.request_decision()")
	if core != null:
		core.request_decision()


## Freezes the node's agent for this many seconds of game time, or until `RL.resume()` when you give none. Its episode
## goes on.
static func pause(node: Node, seconds := 0.0) -> void:
	var core := _core_for(node, "RL.pause()")
	if core != null:
		core.pause(seconds)


## Ends the pause of the node's agent.
static func resume(node: Node) -> void:
	var core := _core_for(node, "RL.resume()")
	if core != null:
		core.resume()


## Writes down a number from your game for the node's agent. Training charts it under the metric's name; outside
## training nothing is kept.
##
## Tagged with the agent's draw version for the curriculum.
static func record(node: Node, metric: RLMetric, value: float) -> void:
	var core := _core_for(node, "RL.record()")
	if core != null:
		core.record(metric, value)


## The node's agent: the node itself, the nearest agent above it, or the agent directly under it when the node is a
## physics body or area. Null when there is none.
##
## An agent directly under a body names itself in the body's RLContract.RLMeta.AGENT_OF_BODY.
static func agent_of(node: Node) -> Node:
	var cursor := node
	while cursor != null:
		if cursor.has_method(RLContract.RLAgentContract.CORE):
			return cursor
		if cursor.has_meta(RLContract.RLMeta.AGENT_OF_BODY):
			return cursor.get_meta(RLContract.RLMeta.AGENT_OF_BODY)
		cursor = cursor.get_parent()
	return null


## The team the node plays for: the node itself when it is an `RLTeam`, its agent's team, or the nearest team above it.
## Null when there is none.
static func team_of(node: Node) -> Node:
	if _is_team(node):
		return node
	var core := _core_of(node)
	return core.team() if core != null else _nearest_team(node)


## Who wins and loses together with the node: its team, or its agent when that has no team. Null when it has neither.
static func side_of(node: Node) -> Node:
	var team := team_of(node)
	return team if team != null else agent_of(node)


static func _nearest_team(node: Node) -> Node:
	var cursor := node
	while cursor != null and not _is_team(cursor):
		cursor = cursor.get_parent()
	return cursor


static func _is_team(node: Node) -> bool:
	return node != null and node.has_method(RLContract.RLTeamContract.CORE)


## The nearest RLEnvironment above the node. Null when there is none.
static func environment_of(node: Node) -> RLEnvironment:
	var cursor := node.get_parent() if node != null else null
	while cursor != null:
		if cursor is RLEnvironment:
			return cursor
		cursor = cursor.get_parent()
	return null


## What this process does in a training run; NONE without an Academy, as when you just play the game.
static func role() -> ProcessRole:
	return Engine.get_meta(RLContract.RLMeta.ROLE, ProcessRole.NONE)


## True in a process that only runs the game for a learner (a worker or an Auto trial). Use it to skip sounds and effects
## nobody sees or hears.
static func is_worker() -> bool:
	var current := role()
	return current == ProcessRole.WORKER or current == ProcessRole.CALIBRATE


## A random number generator for the node: in training it follows the Academy's Seed, so a run repeats. Without an
## Academy it is random. Call it once and keep what it returns: every call starts the same numbers again.
##
## The stream is node/<path> under the run's seed.
static func rng_for(node: Node) -> RandomNumberGenerator:
	if not Engine.has_meta(RLContract.RLMeta.SEED):
		var generator := RandomNumberGenerator.new()
		generator.randomize()
		return generator
	var run: RefCounted = SeedSequence.root(Engine.get_meta(RLContract.RLMeta.SEED))
	return run.spawn("node/%s" % _stream_key(node)).rng()


## The node's path with each engine-made name ("@Node2D@12", which differs between processes) replaced by
## "#<sibling index>", which is the same for the same instantiation order. Warns once when it replaces one.
static func _stream_key(node: Node) -> String:
	var path := String(node.get_path())
	if not path.contains("@"):
		return path
	var segments := PackedStringArray()
	var cursor := node
	while cursor != null:
		var segment := String(cursor.name)
		segments.append("#%d" % cursor.get_index() if segment.begins_with("@") else segment)
		cursor = cursor.get_parent()
	segments.reverse()
	RLLog.warn_once(AUTO_NAMED_NODE, "A node on this path has an engine-made name; its random stream follows its sibling "
			+ "index instead. Name the node to keep its stream when the scene changes.", path)
	return "/" + "/".join(segments)


## The core of the node's agent for a call that needs one; without an agent it warns, once per call name, and is null.
static func _core_for(node: Node, call_name: String) -> RefCounted:
	var core := _core_of(node)
	if core == null:
		RLLog.warn_once(NO_AGENT, "%s has no agent, so the call did nothing." % _described(node), call_name)
	return core


static func _described(node: Node) -> String:
	if node == null:
		return "A null node"
	return "'%s'" % (node.get_path() if node.is_inside_tree() else NodePath(node.name))


static func _core_of(node: Node) -> RefCounted:
	var agent := agent_of(node)
	return agent.call(RLContract.RLAgentContract.CORE) if agent != null else null
