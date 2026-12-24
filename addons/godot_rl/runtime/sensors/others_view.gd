extends RefCounted
## One group of other agents as RLTeamSensor2D and RLTeamSensor3D write it (which differ only in their axes): the nearest
## ones in fixed places, nearest first, zeros in the places that stay empty. Preloaded, no class_name.
##
## Written as three keys: `<group>_in_match` holds 1 per place that is taken, `<group>_position` where it is seen from the
## sensor as a share of the sight range, `<group>_velocity` its velocity as a share of the top speed.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

var _places := 0
var _axes := 0
var _in_match_key: RLObservationKey
var _position_key: RLObservationKey
var _velocity_key: RLObservationKey
var _in_match := PackedFloat32Array()
var _positions := PackedFloat32Array()
var _velocities := PackedFloat32Array()
var _agents: Array[Node] = []
var _distances := PackedFloat32Array()


## The keys a group of `places` writes, with `axes` numbers for each position and velocity.
static func keys_for(group: StringName, places: int, axes: int) -> Array[RLObservationKey]:
	return [
		RLObservationKey.values(group + "_in_match", places, -1.0, 1.0),
		RLObservationKey.values(group + "_position", places * axes, -1.0, 1.0),
		RLObservationKey.values(group + "_velocity", places * axes, -1.0, 1.0),
	]


static func declare(declaration: RLObservationDeclaration, group: StringName, places: int, axes: int) -> void:
	if places == 0:
		return
	for key in keys_for(group, places, axes):
		declaration.add(key)


## Sizes the keys and buffers; does nothing while the places stay the same.
func configure(group: StringName, places: int, axes: int) -> void:
	if places == _places:
		return
	_places = places
	_axes = axes
	if places == 0:
		return
	var keys := keys_for(group, places, axes)
	_in_match_key = keys[0]
	_position_key = keys[1]
	_velocity_key = keys[2]
	_in_match.resize(places)
	_positions.resize(places * axes)
	_velocities.resize(places * axes)


func begin() -> void:
	_agents.clear()
	_distances.clear()


## Takes an agent when it plays and is among the nearest so far. Of two at the same distance, the first one offered counts
## as nearer.
func offer(agent: Node, distance: float) -> void:
	if _places == 0 or not agent.call(RLContract.RLAgentContract.CORE).is_in_match():
		return
	var place := _distances.size()
	while place > 0 and _distances[place - 1] > distance:
		place -= 1
	if place == _places:
		return
	if _agents.size() == _places:
		_agents.pop_back()
		_distances.resize(_places - 1)
	_agents.insert(place, agent)
	_distances.insert(place, distance)


## The agents taken, nearest first.
func agents() -> Array[Node]:
	return _agents


## Clears every place, before the taken ones are set.
func clear_places() -> void:
	_in_match.fill(0.0)
	_positions.fill(0.0)
	_velocities.fill(0.0)


## One axis of the agent in `place`; the shares are cut off at -1 and 1.
func set_axis(place: int, axis: int, position: float, velocity: float) -> void:
	_in_match[place] = 1.0
	_positions[place * _axes + axis] = clampf(position, -1.0, 1.0)
	_velocities[place * _axes + axis] = clampf(velocity, -1.0, 1.0)


func write(obs: RLObservationWriter) -> void:
	if _places == 0:
		return
	obs.add(_in_match_key, _in_match)
	obs.add(_position_key, _positions)
	obs.add(_velocity_key, _velocities)
