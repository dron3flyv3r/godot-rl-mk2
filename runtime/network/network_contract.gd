extends RefCounted
## What the session and a GDScript network (RLNetwork) say to each other.
## runtime_cs/Bridge/RLContract.Network.cs holds the same names. Preloaded, no class_name.

const SCRIPT := "res://addons/godot_rl/runtime/network/network_contract.gd"

## Called with a request (the stream, its inputs with their shapes, whether it reads the action) after _build():
## runs forward() or _heads() on recording tensors and returns the recorded graph JSON.
const TRACE := &"_rl_network_trace"
