class_name RL
extends RefCounted
## GDScript entry points for game code; the same facade as C#'s RL. Each call finds the node's agent
## (the node itself or its nearest agent ancestor) and goes through its _rl_core(), so it works for
## agents of both languages.

## A process's role. Mirrors GodotRL.Distributed.ProcessRole.
enum ProcessRole { NONE, LOCAL, LEARNER, WORKER, CALIBRATE }
## How the game says an episode ended. Mirrors GodotRL.Training.EpisodeResult.
enum EpisodeResult { NONE, SUCCESS, FAILURE }


## Adds reward to the agent of `node` (RLStd.Rewards.UNLABELED without a source).
static func add_reward(node: Node, amount: float, source: RLRewardSource = null) -> void:
	push_error("RL.add_reward: not implemented")


## Ends the episode of the agent of `node` at the end of this step.
static func end_episode(node: Node, result: EpisodeResult = EpisodeResult.NONE) -> void:
	push_error("RL.end_episode: not implemented")


## Ends the episode without a terminal outcome (time limit, reset): the value bootstraps.
static func interrupt(node: Node) -> void:
	push_error("RL.interrupt: not implemented")


## A game metric (game/<name>), tagged with the agent's draw version for the curriculum.
static func record(node: Node, metric: RLMetric, value: float) -> void:
	push_error("RL.record: not implemented")


## The agent node of `node` (itself or its nearest agent ancestor); null when none.
static func agent_of(node: Node) -> Node:
	push_error("RL.agent_of: not implemented")
	return null


## The RLEnvironment above `node`; null when none.
static func environment_of(node: Node) -> RLEnvironment:
	push_error("RL.environment_of: not implemented")
	return null


## This process's role; ProcessRole.NONE without an Academy.
static func role() -> ProcessRole:
	return ProcessRole.NONE


## The node's reproducible random stream (node/<path> under the run's seed); random without an Academy.
static func rng_for(node: Node) -> RandomNumberGenerator:
	push_error("RL.rng_for: not implemented")
	return null
