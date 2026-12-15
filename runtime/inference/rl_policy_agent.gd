class_name RLPolicyAgent
extends RefCounted
## One agent's use of an RLPolicy: its rng, mode and its own memory state. Twin of
## GodotRL.Inference.PolicyAgent.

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


## Acts and keeps the next state.
func act(observation: PackedFloat32Array, mask: PackedByteArray) -> PackedFloat32Array:
	var actions := policy.act(observation, mask, 1, deterministic, temperature, rng, state)
	if policy.graph != null and policy.graph.state_size > 0:
		state = policy.graph.next_state()
	return actions


## A fresh state at an episode start (the agent's memory reset).
func reset_memory() -> void:
	if policy != null and policy.graph != null and policy.graph.state_size > 0:
		state = policy.graph.reset_state(1)
	else:
		state = PackedFloat64Array()
