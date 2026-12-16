@tool
extends RefCounted
## The numbers behind a chart: exponential smoothing over x, thinning a line to the screen's pixel columns, round tick
## positions, axis labels, and the nearest point to an x. Preloaded, no class_name.


## Exponential moving average: each point keeps `weight` of the average so far and adds (1 - weight) of itself.
## Debiased (as TensorBoard does): the first points are the mean of what came so far, not pulled towards 0. Weight 0
## leaves the values as they are.
static func ema(values: PackedFloat32Array, weight: float, into: PackedFloat32Array) -> PackedFloat32Array:
	into.resize(values.size())
	var keep := clampf(weight, 0.0, 0.9999)
	var sum := 0.0
	var norm := 0.0
	for i in values.size():
		sum = sum * keep + values[i] * (1.0 - keep)
		norm = norm * keep + (1.0 - keep)
		into[i] = sum / norm
	return into


## The per-point weight that smooths the same however densely the points lie: `smoothing` is kept across each
## 1/`span` of the points in view, so 7,000 episodes in view are smoothed over as wide a stretch as 70 are.
static func point_weight(smoothing: float, points_in_view: int, span: float) -> float:
	if smoothing <= 0.0 or points_in_view <= 0:
		return 0.0
	return pow(clampf(smoothing, 0.0, 0.999), span / points_in_view)


## A polyline thinned to what a screen can show: for each pixel column its lowest and highest point, in the order
## they came (one point when the column has one value). The line looks the same, drawn from at most two points a column.
static func envelope(points: PackedVector2Array) -> PackedVector2Array:
	var thinned := PackedVector2Array()
	var i := 0
	while i < points.size():
		var column := floorf(points[i].x)
		var low := i
		var high := i
		var j := i + 1
		while j < points.size() and floorf(points[j].x) == column:
			if points[j].y < points[low].y:
				low = j
			if points[j].y > points[high].y:
				high = j
			j += 1
		thinned.append(points[mini(low, high)])
		if low != high:
			thinned.append(points[maxi(low, high)])
		i = j
	return thinned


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


## About `count` round positions between low and high (steps of 1, 2 or 5 times a power of ten).
static func ticks(low: float, high: float, count := 4) -> PackedFloat64Array:
	var result := PackedFloat64Array()
	if not (high > low) or count < 1:
		return result
	var raw := (high - low) / count
	var power := pow(10.0, floor(log(raw) / log(10.0)))
	var step := power
	for factor: float in [1.0, 2.0, 5.0, 10.0]:
		step = power * factor
		if step >= raw:
			break
	var value: float = ceil(low / step) * step
	while value <= high + step * 1e-6:
		result.append(value)
		value += step
	return result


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
		return "%d:%02d:%02d" % [whole / 3600, (whole / 60) % 60, whole % 60]
	return "%d:%02d" % [whole / 60, whole % 60]


## A value as an axis or tooltip label, with as many decimals as its size needs.
static func value_label(value: float) -> String:
	var magnitude := absf(value)
	if magnitude >= 1000.0:
		return steps_label(value)
	if magnitude >= 10.0 or is_zero_approx(value):
		return "%.1f" % value
	if magnitude >= 1.0:
		return "%.2f" % value
	return "%.3f" % value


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
