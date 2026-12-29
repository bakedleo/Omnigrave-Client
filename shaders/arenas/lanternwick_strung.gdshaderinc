#include "res://shaders/place.gdshaderinc"
// The strings of lights hang between poles and swing in the evening wind. `f` runs from one pole to the next.
vec3 strung(vec3 p, float f) {
	float slack = 4. * f * (1. - f), t = arena_time, w = sin(t * 1.25 + p.y * .7 + p.x) + .45 * sin(t * 2.7 + p.y * 1.6);
	return p + vec3(.075 * w, .02 * sin(t * 1.9 + p.y), .02 * abs(w)) * slack;
}
