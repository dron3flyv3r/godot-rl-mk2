extends RefCounted
## Twin of GodotRL.Seeding.SeedSequence (SplitMix64 mixing, FNV-1a labels). Same derivation, same seeds;
## a golden written by C# proves it. Preloaded, no class_name.

var state := 0


static func root(seed: int) -> RefCounted:
	push_error("seed_sequence.root: not implemented")
	return null


func spawn(label: String) -> RefCounted:
	push_error("seed_sequence.spawn: not implemented")
	return null


func spawn_index(index: int) -> RefCounted:
	push_error("seed_sequence.spawn_index: not implemented")
	return null


func get_seed() -> int:
	return state


func rng() -> RandomNumberGenerator:
	push_error("seed_sequence.rng: not implemented")
	return null
