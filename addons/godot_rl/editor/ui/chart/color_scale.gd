@tool
extends RefCounted
## The colours of values from low to high, made from the editor's theme: SEQUENTIAL goes from near the background over the
## accent towards the text colour, DIVERGING from one hue over a quiet middle to the opposite hue. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

enum RLKind { SEQUENTIAL, DIVERGING }

const STEPS := 256
## How far from the background the lowest value and the quiet middle are.
const LOWEST := 0.18
const MIDDLE := 0.14
## How far from the accent towards the text the highest value is.
const HIGHEST := 0.55


## STEPS colours from the lowest value to the highest.
static func colors(control: Control, kind: RLKind) -> PackedColorArray:
	var background := RLTheme.field(control)
	var text := RLTheme.text(control)
	var stops := PackedColorArray()
	if kind == RLKind.DIVERGING:
		stops = [RLTheme.opposite(control), background.lerp(text, MIDDLE), RLTheme.run(control, 0)]
	else:
		var accent := RLTheme.accent(control)
		stops = [background.lerp(accent, LOWEST), accent, accent.lerp(text, HIGHEST)]
	var found := PackedColorArray()
	for i in STEPS:
		var along := 2.0 * i / (STEPS - 1)
		found.append(stops[0].lerp(stops[1], along) if along < 1.0 else stops[1].lerp(stops[2], along - 1.0))
	return found


## The lowest and the highest finite value; around 0 when DIVERGING. (0, 0) without any.
static func range_of(values: PackedFloat32Array, kind: RLKind) -> Vector2:
	var low := INF
	var high := -INF
	for value in values:
		if is_finite(value):
			low = minf(low, value)
			high = maxf(high, value)
	if low > high:
		return Vector2.ZERO
	if kind == RLKind.DIVERGING:
		var far := maxf(absf(low), absf(high))
		return Vector2(-far, far)
	return Vector2(low, high)


## Which of the STEPS colours `value` has in `range_`: the middle one when there is one value only, an end for an infinity.
static func step_of(value: float, range_: Vector2) -> int:
	if range_.y <= range_.x and is_finite(value):
		@warning_ignore("integer_division")
		return STEPS / 2
	var span := float(range_.y) - float(range_.x)
	var share := (value - range_.x) / span if is_finite(value) else (1.0 if value > 0.0 else 0.0)
	return clampi(roundi(share * (STEPS - 1)), 0, STEPS - 1)


## A picture of `size` pixels, one for each value and row by row; a pixel without a value (NaN) is clear. `steps`: STEPS colours.
static func image_of(values: PackedFloat32Array, size: Vector2i, range_: Vector2, steps: PackedColorArray) -> Image:
	var inks := PackedInt32Array()
	for color in steps:
		inks.append(color.to_abgr32())
	var pixels := PackedInt32Array()
	pixels.resize(size.x * size.y)
	var low := float(range_.x)
	var steps_a_unit := (STEPS - 1) / (float(range_.y) - low) if range_.y > range_.x else 0.0
	for i in mini(pixels.size(), values.size()):
		var value := values[i]
		if steps_a_unit > 0.0 and is_finite(value):
			pixels[i] = inks[clampi(roundi((value - low) * steps_a_unit), 0, STEPS - 1)]
		elif not is_nan(value):
			pixels[i] = inks[step_of(value, range_)]
	return Image.create_from_data(size.x, size.y, false, Image.FORMAT_RGBA8, pixels.to_byte_array())


## The one of `choices` that is easiest to read on `background`.
static func readable_on(background: Color, choices: PackedColorArray) -> Color:
	var best := choices[0]
	for choice in choices:
		if absf(choice.get_luminance() - background.get_luminance()) > absf(best.get_luminance() - background.get_luminance()):
			best = choice
	return best
