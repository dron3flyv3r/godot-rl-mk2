extends RefCounted
## Twin of GodotRL.Seeding.SeedSequence (SplitMix64 mixing, FNV-1a labels). Same derivation, same seeds;
## a golden written by C# proves it. Preloaded, no class_name.
##
## GDScript ints are signed 64-bit and wrap on overflow like C#'s unchecked ulong arithmetic; right
## shifts are masked to be logical. The constants are the C# ones as signed values.

const _GOLDEN_GAMMA := -7046029254386353131  # 0x9E3779B97F4A7C15
const _MIX_1 := -4658895280553007687  # 0xBF58476D1CE4E5B9
const _MIX_2 := -7723592293110705685  # 0x94D049BB133111EB
const _INDEX_SALT := -3335678366873096957  # 0xD1B54A32D192ED03
const _FNV_OFFSET := -3750763034362895579  # 0xCBF29CE484222325
const _FNV_PRIME := 1099511628211  # 0x100000001B3

var state := 0


static func root(seed_: int) -> RefCounted:
	return _made(_mix(seed_))


func spawn(label: String) -> RefCounted:
	return _made(_mix(state ^ _fnv(label)))


func spawn_index(index: int) -> RefCounted:
	return _made(_mix(state ^ _mix(index ^ _INDEX_SALT)))


func get_seed() -> int:
	return state


## A Godot generator seeded with this sequence's state (Godot's own algorithm, not the C# Rng's).
func rng() -> RandomNumberGenerator:
	var generator := RandomNumberGenerator.new()
	generator.seed = state
	return generator


static func _made(state_: int) -> RefCounted:
	var sequence: RefCounted = load("res://addons/godot_rl/runtime/seed_sequence.gd").new()
	sequence.state = state_
	return sequence


static func _mix(z: int) -> int:
	z += _GOLDEN_GAMMA
	z = (z ^ _shift_right(z, 30)) * _MIX_1
	z = (z ^ _shift_right(z, 27)) * _MIX_2
	return z ^ _shift_right(z, 31)


static func _shift_right(value: int, bits: int) -> int:
	return (value >> bits) & ((1 << (64 - bits)) - 1)


static func _fnv(label: String) -> int:
	var mixed := _FNV_OFFSET
	for b in label.to_utf8_buffer():
		mixed = (mixed ^ b) * _FNV_PRIME
	return mixed
