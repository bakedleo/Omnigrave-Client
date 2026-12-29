#ifndef HAS_STIRS
#define HAS_STIRS
// What touched the table a moment ago (ArenaView.Stir): place, time and power of the last four.
#include "res://shaders/place.gdshaderinc"
global uniform vec4 arena_stir_0;
global uniform vec4 arena_stir_1;
global uniform vec4 arena_stir_2;
global uniform vec4 arena_stir_3;

vec3 stir_of(vec2 p, vec4 s, float speed, float tight) {
	float age = arena_time - s.z;
	if (s.w <= 0. || age < 0. || age > 1.7) return vec3(0.);
	vec2 d = p - s.xy;
	float r = length(d) + 1e-4, w = r - .7 - age * speed, e = exp(-w * w * tight) * s.w * (1. - age / 1.7) * (1. - smoothstep(1.4, 4.4, r));
	return vec3(d / r * cos(w * 9.) * e, max(0., cos(w * 9.)) * e);
}

// Rings that run outward from each touch: which way they push (xy) and how high they stand (z). `tight`: 6 for water, 26 for a thin line.
vec3 stirred(vec2 p, float speed, float tight) {
	return stir_of(p, arena_stir_0, speed, tight) + stir_of(p, arena_stir_1, speed, tight) + stir_of(p, arena_stir_2, speed, tight) + stir_of(p, arena_stir_3, speed, tight);
}
#endif
