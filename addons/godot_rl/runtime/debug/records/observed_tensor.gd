@tool
extends RefCounted
## One tensor input of the inspected agent as the Agent dock shows it: its name (under its sensor's), shape, declared
## range, each value as given and what the policy got. An image comes without its values, which are thousands. Preloaded, no
## class_name.

var name := ""
var shape := PackedInt32Array()
var is_image := false
var low := 0.0
var high := 0.0
var raw := PackedFloat32Array()
var scaled := PackedFloat32Array()
