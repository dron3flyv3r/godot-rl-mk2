@tool
extends RefCounted
## The numbers behind a chart: exponential smoothing over x, thinning a line to the screen's pixel columns, the part of a
## series a view shows, a band of the raw values, a line cut into dots, round tick positions, axis labels, and the nearest point to an x. Preloaded, no class_name.

const MIN_BAND_HEIGHT := 1.0
## A band's columns are this many pixels wide: narrower, a column of values that happen to lie close pinches the band
## to a hair.
const BAND_COLUMN_PIXELS := 4.0
## The share of the view a point is averaged over when the smoothing is 0.5.
const SMOOTHING_REACH := 0.03
## Seconds between time ticks, so a tick falls on a whole second, minute or hour.
const TIME_STEPS: Array[float] = [1.0, 2.0, 5.0, 10.0, 15.0, 30.0, 60.0, 120.0, 300.0, 600.0, 900.0, 1800.0, 3600.0, 7200.0, 14400.0,
		21600.0, 43200.0, 86400.0]
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const THOUSAND := 1e3
const MILLION := 1e6
## From here numbers are written with an exponent.
const LARGEST_IN_MILLIONS := 1e10
## More decimals than this are written with an exponent.
const MOST_DECIMALS := 6
## Values closer than this share of their size are one value: a 32-bit float cannot tell the ticks between them apart.
const LEAST_RELATIVE_RANGE := 1e-5
const LARGEST_FLOAT32 := 3.4028234e38


## The x distance over which a point's weight falls to 1/e for `smoothing` (0 .. 0.99) in a view `width` wide: 0 for no
## smoothing. It grows as s / (1 - s), the reach of TensorBoard's smoothing, but counted in x and in shares of the view,
## so a run of 7,000 points is as smooth as one of 70 and a zoomed view as smooth as the whole.
static func time_constant(smoothing: float, width: float) -> float:
	if smoothing <= 0.0 or width <= 0.0:
		return 0.0
	var clamped := clampf(smoothing, 0.0, 0.99)
	return width * SMOOTHING_REACH * clamped / (1.0 - clamped)


## Exponential moving average over x: each point is the average of itself and the points before it, a point `d` earlier
## weighing exp(-d / tau). Debiased (as TensorBoard does): the first points are the mean of what came so far, not pulled
## towards 0. A tau of 0 leaves the values as they are.
static func smoothed(xs: PackedFloat64Array, values: PackedFloat32Array, tau: float) -> PackedFloat32Array:
	var result := PackedFloat32Array()
	result.resize(values.size())
	var sum := 0.0
	var norm := 0.0
	for i in values.size():
		var keep := exp(-(xs[i] - xs[i - 1]) / tau) if i > 0 and tau > 0.0 else 0.0
		sum = sum * keep + values[i]
		norm = norm * keep + 1.0
		result[i] = sum / norm
	return result


## The faint band under a line as a triangle strip: a top and a bottom vertex at every pixel column from the first raw
## point's x to the last's (and inside `left` .. `right`, the plot). A column spans the lowest and highest raw value
## within BAND_COLUMN_PIXELS around it; a half of the window with no raw point in it (between sparse points) takes the
## raw line's height at the window's edge on that side instead, so the band hugs the line between sparse points and
## never breaks into slivers. It is widened to take in the smoothed line at that column (`smooth`, the smoothed points
## in the same coordinates), so the line never leaves its band. A column keeps at least MIN_BAND_HEIGHT so a single
## value still shows.
static func band(points: PackedVector2Array, smooth: PackedVector2Array, left := -INF, right := INF) -> PackedVector2Array:
	var strip := PackedVector2Array()
	if points.is_empty():
		return strip
	var first := int(maxf(floorf(points[0].x), floorf(left)))
	var last := int(minf(ceilf(points[points.size() - 1].x), ceilf(right)))
	var reach := BAND_COLUMN_PIXELS * 0.5
	var window := Vector2i.ZERO
	var along := 0
	var left_edge := 0
	var right_edge := 0
	for column in range(first, last + 1):
		var x := float(column)
		window = _band_window(points, x, reach, window)
		var low := INF
		var high := -INF
		for i in range(window.x, window.y):
			low = minf(low, points[i].y)
			high = maxf(high, points[i].y)
		if not _window_has_point_left_of(points, x, window):
			left_edge = _segment_at(points, x - reach, left_edge)
			var height := _height_at(points, x - reach, left_edge)
			low = minf(low, height)
			high = maxf(high, height)
		if not _window_has_point_right_of(points, x, window):
			right_edge = _segment_at(points, x + reach, right_edge)
			var height := _height_at(points, x + reach, right_edge)
			low = minf(low, height)
			high = maxf(high, height)
		if not smooth.is_empty():
			along = _segment_at(smooth, x, along)
			var line := _height_at(smooth, x, along)
			low = minf(low, line)
			high = maxf(high, line)
		var middle := (low + high) * 0.5
		var half := maxf(high - low, MIN_BAND_HEIGHT) * 0.5
		strip.append(Vector2(x, middle - half))
		strip.append(Vector2(x, middle + half))
	return strip


## The points within `reach` of x: the first index at or after x - reach and the first at or after x + reach (an end,
## exclusive), moved on from the window of the column before.
static func _band_window(points: PackedVector2Array, x: float, reach: float, before: Vector2i) -> Vector2i:
	var start := before.x
	while start < points.size() and points[start].x < x - reach:
		start += 1
	var end := maxi(before.y, start)
	while end < points.size() and points[end].x < x + reach:
		end += 1
	return Vector2i(start, end)


## Whether the window holds a point at or before x.
static func _window_has_point_left_of(points: PackedVector2Array, x: float, window: Vector2i) -> bool:
	return window.x < window.y and points[window.x].x <= x


## Whether the window holds a point at or after x.
static func _window_has_point_right_of(points: PackedVector2Array, x: float, window: Vector2i) -> bool:
	return window.x < window.y and points[window.y - 1].x >= x


## The segment of polyline `line` that x falls in (the index of its first point), searched on from `from`.
static func _segment_at(line: PackedVector2Array, x: float, from: int) -> int:
	var at := from
	while at + 1 < line.size() - 1 and line[at + 1].x <= x:
		at += 1
	return at


## The height of polyline `line` at x, on its segment `at`; the end's height beyond an end.
static func _height_at(line: PackedVector2Array, x: float, at: int) -> float:
	if line.size() == 1 or x <= line[0].x:
		return line[0].y
	if x >= line[line.size() - 1].x:
		return line[line.size() - 1].y
	var from := line[at]
	var to := line[at + 1]
	return from.y if to.x <= from.x else lerpf(from.y, to.y, (x - from.x) / (to.x - from.x))


## The points of a series (ascending xs) a view from low to high shows, as (x, value): those inside it and, where the
## series goes on past an edge, its value at that edge (between the last point inside and the first outside), so a
## line zoomed into reaches across the whole view.
static func in_view(xs: PackedFloat64Array, values: PackedFloat32Array, low: float, high: float) -> PackedVector2Array:
	var count := mini(xs.size(), values.size())
	var seen := PackedVector2Array()
	if count == 0:
		return seen
	var first := mini(xs.bsearch(low), count)
	var end := mini(xs.bsearch(high, false), count)
	if first > 0 and first < count:
		seen.append(Vector2(low, _value_between(xs, values, first - 1, low)))
	for i in range(first, end):
		seen.append(Vector2(xs[i], values[i]))
	if end > 0 and end < count:
		seen.append(Vector2(high, _value_between(xs, values, end - 1, high)))
	return seen


## Only the points between low and high, for a series drawn as dots.
static func points_between(xs: PackedFloat64Array, values: PackedFloat32Array, low: float, high: float) -> PackedVector2Array:
	var seen := PackedVector2Array()
	for i in range(xs.bsearch(low), mini(xs.bsearch(high, false), values.size())):
		seen.append(Vector2(xs[i], values[i]))
	return seen


static func _value_between(xs: PackedFloat64Array, values: PackedFloat32Array, at: int, x: float) -> float:
	var span := xs[at + 1] - xs[at]
	return values[at] if span <= 0.0 else lerpf(values[at], values[at + 1], (x - xs[at]) / span)


## A polyline thinned to one point a pixel column: the mean of the column's points.
static func column_means(points: PackedVector2Array) -> PackedVector2Array:
	var thinned := PackedVector2Array()
	var i := 0
	while i < points.size():
		var column := floorf(points[i].x)
		var sum := Vector2.ZERO
		var j := i
		while j < points.size() and floorf(points[j].x) == column:
			sum += points[j]
			j += 1
		thinned.append(sum / (j - i))
		i = j
	return thinned


## `points` as a dotted line: pieces `dash` pixels long with `gap` pixels between them, measured along the whole line
## (so the dots keep their rhythm across the line's many short segments), as start-end pairs for draw_multiline().
static func dashes(points: PackedVector2Array, dash: float, gap: float) -> PackedVector2Array:
	var pairs := PackedVector2Array()
	var period := dash + gap
	var along := 0.0
	for i in range(1, points.size()):
		var from := points[i - 1]
		var length := from.distance_to(points[i])
		var walked := 0.0
		while walked < length:
			var phase := fmod(along + walked, period)
			var piece := minf((dash - phase) if phase < dash else (period - phase), length - walked)
			if phase < dash:
				pairs.append(from.lerp(points[i], walked / length))
				pairs.append(from.lerp(points[i], (walked + piece) / length))
			walked += piece
		along += length
	return pairs


## Whether an axis can run from low to high.
static func are_apart(low: float, high: float) -> bool:
	return high - low > maxf(absf(low), absf(high)) * LEAST_RELATIVE_RANGE


## The room around a single value on an axis.
static func margin_of(value: float) -> float:
	return maxf(1.0, absf(value) * 1e-3)


## Low and high as a range, kept inside what a Vector2 holds.
static func as_range(low: float, high: float) -> Vector2:
	return Vector2(maxf(low, -LARGEST_FLOAT32), minf(high, LARGEST_FLOAT32))


## The distance between ticks: 1, 2 or 5 times a power of ten, about `count` of them between low and high.
static func tick_step(low: float, high: float, count := 4) -> float:
	if not (high > low) or count < 1:
		return 0.0
	var raw := (high - low) / count
	var power := pow(10.0, floor(log(raw) / log(10.0)))
	var step := power
	for factor: float in [1.0, 2.0, 5.0, 10.0]:
		step = power * factor
		if step >= raw:
			break
	return step


## About `count` round positions between low and high (steps of 1, 2 or 5 times a power of ten).
static func ticks(low: float, high: float, count := 4) -> PackedFloat64Array:
	return ticks_every(low, high, tick_step(low, high, count))


## The multiples of `step` between low and high.
static func ticks_every(low: float, high: float, step: float) -> PackedFloat64Array:
	var result := PackedFloat64Array()
	if not (step > 0.0) or not (high > low):
		return result
	var value: float = ceil(low / step) * step
	while value <= high + step * 1e-6:
		result.append(value)
		value += step
	return result


## The time ticks: the smallest of TIME_STEPS (a whole number of seconds, minutes or hours) that leaves about `count`.
static func time_step(low: float, high: float, count := 4) -> float:
	if not (high > low) or count < 1:
		return 0.0
	for step in TIME_STEPS:
		if step >= (high - low) / count:
			return step
	return TIME_STEPS[TIME_STEPS.size() - 1]


## The labels of axis ticks `step` apart, all with as many decimals as the step needs and the same unit (k, M), so none
## repeats or reads "-0.0": 0, 0.5, 1.0 ... or 2.00k, 2.05k, 2.10k.
static func tick_labels(ticks_: PackedFloat64Array, step: float) -> PackedStringArray:
	var largest := 0.0
	for tick in ticks_:
		largest = maxf(largest, absf(tick))
	var unit := MILLION if largest >= MILLION else (THOUSAND if largest >= THOUSAND else 1.0)
	var suffix := "M" if unit == MILLION else ("k" if unit == THOUSAND else "")
	var decimals := maxi(ceili(-log(step / unit) / log(10.0) - 1e-9), 0) if step > 0.0 else 0
	var labels := PackedStringArray()
	if largest >= LARGEST_IN_MILLIONS or decimals > MOST_DECIMALS:
		var digits := NumberText.power_of_ten(maxf(largest, step)) - NumberText.power_of_ten(step) + 1
		for tick in ticks_:
			labels.append(NumberText.significant(tick if absf(tick) > step * 1e-6 else 0.0, digits))
		return labels
	for tick in ticks_:
		var shown := snappedf(tick / unit, pow(10.0, -decimals))
		labels.append("0" if is_zero_approx(shown) else ("%." + str(decimals) + "f") % shown + suffix)
	return labels


## A step count as an axis label: 950, 50k, 1.2M.
static func steps_label(value: float) -> String:
	var magnitude := absf(value)
	if not (magnitude < LARGEST_IN_MILLIONS):
		return NumberText.short(value)
	if magnitude >= 1e6:
		return _trimmed(value / 1e6) + "M"
	if magnitude >= 1e3:
		return _trimmed(value / 1e3) + "k"
	return str(roundi(value))


## Seconds as an axis label: 0:45, 12:05, 1:02:03.
static func time_label(seconds: float) -> String:
	var whole := maxi(roundi(seconds), 0)
	if whole >= 3600:
		@warning_ignore("integer_division")
		return "%d:%02d:%02d" % [whole / 3600, (whole / 60) % 60, whole % 60]
	@warning_ignore("integer_division")
	return "%d:%02d" % [whole / 60, whole % 60]


## A value as a tooltip label, with as many decimals as its size needs; "0" for a value that rounds to 0 (never "-0.0").
static func value_label(value: float) -> String:
	var magnitude := absf(value)
	if magnitude >= 1000.0 or is_nan(value):
		return steps_label(value)
	var text := "%.1f" % value if magnitude >= 10.0 else ("%.2f" % value if magnitude >= 1.0 else "%.3f" % value)
	return "0" if is_zero_approx(float(text)) else text


## The index of the point whose x is nearest `x` in ascending `xs`; -1 when empty.
static func nearest(xs: PackedFloat64Array, x: float) -> int:
	if xs.is_empty():
		return -1
	var i := xs.bsearch(x)
	if i <= 0:
		return 0
	if i >= xs.size():
		return xs.size() - 1
	return i if absf(xs[i] - x) < absf(x - xs[i - 1]) else i - 1


static func _trimmed(value: float) -> String:
	var text := "%.1f" % value
	return text.trim_suffix(".0")
