class_name RLPolicyAgent
extends RefCounted
## One agent's use of an RLPolicy: its row buffers, rng, mode.

var policy: RLPolicy
var deterministic := true
var temperature := 1.0
var rng := RandomNumberGenerator.new()


func _init(policy_: RLPolicy = null) -> void:
	policy = policy_


func act(observation: PackedFloat32Array, mask: PackedByteArray) -> PackedFloat32Array:
	return policy.act(observation, mask, 1, deterministic, temperature, rng)
