@tool
extends RefCounted
## The numbers behind a chart: exponential smoothing over x, thinning a line to the screen's pixel columns, a band of
## the raw values, a line cut into dots, round tick positions, axis labels, and the nearest point to an x. Preloaded, no class_name.

const MIN_BAND_HEIGHT := 1.0
## A band's columns are this many pixels wide: narrower, a column of values that happen to lie close pinches the band
## to a hair.
const BAND_COLUMN_PIXELS := 4.0
## The share of the view a point is averaged over when the smoothing is 0.5.
const SMOOTHING_REACH := 0.03
## Seconds between time ticks, so a tick falls on a whole second, minute or hour.
const TIME_STEPS: Array[float] = [1.0, 2.0, 5.0, 10.0, 15.0, 30.0, 60.0, 120.0, 300.0, 600.0, 900.0, 1800.0, 3600.0, 7200.0, 14400.0,
		21600.0, 43200.0, 86400.0]
const THOUSAND := 1e3
const MILLION := 1e6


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


## The lowest and highest point of each column of BAND_COLUMN_PIXELS as a triangle strip (the top and the bottom of one
## column, then the next column's): a faint band under a line, drawn in one piece. A column keeps at least
## MIN_BAND_HEIGHT so a single value still shows.
static func band(points: PackedVector2Array) -> PackedVector2Array:
	var strip := PackedVector2Array()
	var i := 0
	while i < points.size():
		var column := floorf(points[i].x / BAND_COLUMN_PIXELS)
		var low := points[i].y
		var high := points[i].y
		var j := i + 1
		while j < points.size() and floorf(points[j].x / BAND_COLUMN_PIXELS) == column:
			low = minf(low, points[j].y)
			high = maxf(high, points[j].y)
			j += 1
		var middle := (low + high) * 0.5
		var half := maxf(high - low, MIN_BAND_HEIGHT) * 0.5
		strip.append(Vector2((column + 0.5) * BAND_COLUMN_PIXELS, middle - half))
		strip.append(Vector2((column + 0.5) * BAND_COLUMN_PIXELS, middle + half))
		i = j
	return strip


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


## The distance between ticks: 1, 2 or 5 times a power of ten, about `count` of them between low and high.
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
	for tick in ticks_:
		var shown := snappedf(tick / unit, pow(10.0, -decimals))
		labels.append("0" if is_zero_approx(shown) else ("%." + str(decimals) + "f") % shown + suffix)
	return labels


## A step count as an axis label: 950, 50k, 1.2M.
static func steps_label(value: float) -> String:
	var magnitude := absf(value)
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
	if magnitude >= 1000.0:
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
