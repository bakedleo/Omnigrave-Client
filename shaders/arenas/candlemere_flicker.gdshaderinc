#ifndef FLICKER
#define FLICKER
// How a flame's light goes up and down (0 to 1, mostly near .8), the air that bends it, and how a candle hangs in the air.
#include "res://shaders/noise.gdshaderinc"
float flicker(float seed) {
	float t = arena_time + seed * 37.;
	return clamp(.5 + .55 * g_noise(vec2(t * 1.7, seed * 9.)) + .22 * g_noise(vec2(t * 7.3, seed)) - .55 * smoothstep(.78, .95, g_noise(vec2(t * .45, seed * 5. + 3.))), .12, 1.);
}
vec2 draught(float seed) { return vec2(g_noise(vec2(arena_time * 1.1, seed * 7.)) - .5, g_noise(vec2(arena_time * 1.3, seed * 3. + 8.)) - .5) * 2.; }
vec3 hover(vec4 look) { return look.w * look.x * vec3(.35 * sin(arena_time * .23 + look.z * 40.), .35 * cos(arena_time * .19 + look.z * 60.), 1.3 * sin(arena_time * .6 + look.z * 50.)); }
#endif
