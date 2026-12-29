shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// What pours over a cliff, water or fire: drawn bands that run down, faster toward the foot, ragged at the sides. UV across and up, UV2 its size.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec3 light : source_color = vec3(.89, .97, .98);
uniform vec3 mid : source_color = vec3(.56, .82, .86);
uniform vec3 dark : source_color = vec3(.23, .56, .65);
uniform float pace = 1.;
uniform float glow = 1.;
uniform float bright = .55; // less of its light the higher this is
uniform float drawn_out = 1.; // how long its strands are
varying vec2 size;

void vertex() { size = UV2; }

void fragment() {
	float t = arena_time * pace, x = (UV.x - .5) * size.x, z = UV.y * size.y, fall = sqrt(max(0., 1.02 - UV.y)) * 9. / drawn_out;
	float side = min(UV.x, 1. - UV.x) * size.x;
	if (side < 1.4 * g_noise(vec2(x * .2, fall * 1.1 - t * 1.4)) + .5 * (1. - UV.y)) discard;
	// Strands: long ones, finer ones between, and knots of foam that ride down on them.
	float a = g_noise(vec2(x * .34, fall * .9 - t * 1.25)), b = g_noise(vec2(x * .95 + 4., fall * 1.7 - t * 2.3)), c = g_noise(vec2(x * 1.9 + 9., fall * 3.1 - t * 3.6));
	float k = a * .55 + b * .33 + c * .12 + .12 * UV.y;
	vec3 o = mix(dark, mid, smoothstep(.4, .43, k));
	o = mix(o, light, max(smoothstep(bright, bright + .03, k), 1. - smoothstep(.02, .1, UV.y * (bright > .56 ? 1.8 : 1.) + .05 * (b - .5))));
	// The lip is thin and bright, the middle fuller than the edges.
	o = mix(o, light, smoothstep(.965, .99, UV.y + .02 * (b - .5)) * .7);
	o *= .86 + .14 * smoothstep(0., .22, min(UV.x, 1. - UV.x));
	ALBEDO = haze(o * glow, -VERTEX.z * .7);
}
