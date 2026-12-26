# docs: internal
class_name RLPolicyAgent
extends RefCounted
## One agent's use of an RLPolicy: its rng, mode and its own memory state. Twin of
## GodotRL.Inference.PolicyAgent. Make it with RLPolicy.new_agent(seed).

## How an action is picked. Mirrors GodotRL.Actions.ActMode (greedy or sampled, with a temperature).
var deterministic := true
var temperature := 1.0
var policy: RLPolicy
var rng := RandomNumberGenerator.new()
## The agent's memory state; empty without memory.
var state := PackedFloat64Array()


func _init(policy_: RLPolicy = null) -> void:
	policy = policy_
	reset_memory()


## Acts and keeps the next state. Empty, with the state as it was, when the network could not run. The returned array is the policy's own, overwritten by its next act.
func act(observation: PackedFloat32Array, mask: PackedByteArray) -> PackedFloat32Array:
	var actions := policy.act(observation, mask, 1, deterministic, temperature, rng, state)
	if _has_memory() and not actions.is_empty():
		var next := policy.graph.next_state()
		for k in state.size():
			state[k] = next[k]
	return actions


## A fresh state at an episode start (the agent's memory reset).
func reset_memory() -> void:
	if _has_memory():
		state = policy.graph.reset_state(1)
	else:
		state = PackedFloat64Array()


func _has_memory() -> bool:
	return policy != null and policy.graph != null and policy.graph.state_size > 0
