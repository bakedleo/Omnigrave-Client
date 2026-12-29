shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// A ring of ice and dust: thousands of bands, a gap or two, the shadow of its planet, and grains that glitter when the sun stands behind them.
// VERTEX is the place in radii of the planet, seen from the eye.
#include "res://shaders/arenas/astral_far.gdshaderinc"
uniform vec3 centre; // way times distance
uniform float inner = 1.32;
uniform float outer = 2.12;
uniform vec2 gaps = vec2(1.75, 1.97);
uniform float seed = 1.;
uniform float strength = .88;
uniform vec3 pale = vec3(.96, .86, .68);
uniform vec3 deep = vec3(.52, .34, .20);
varying vec3 at;

void vertex() {
	at = VERTEX;
	POSITION = far_off(VERTEX, VIEW_MATRIX, PROJECTION_MATRIX);
}

void fragment() {
	vec3 d = normalize(at), p = at - centre;
	float r = length(p), px = max(fwidth(r), 1e-5), away = length(at);
	// Behind the planet, or before it?
	float b = dot(d, centre), miss = sqrt(max(0., dot(centre, centre) - b * b)), hid = away > b ? 1. - smoothstep(1. - fwidth(miss), 1. + fwidth(miss), miss) : 0.;
	float fine = 1. - smoothstep(.003, .02, px);
	float band = .34 + .42 * smoothstep(.40, .52, g_noise(vec2(r * 17., seed))) + (.16 * smoothstep(.42, .58, g_noise(vec2(r * 55., seed + 3.))) + .12 * (g_noise(vec2(r * 210., seed + 5.)) - .5)) * fine;
	band *= smoothstep(inner, inner + .07, r) * (1. - smoothstep(outer - .08, outer, r));
	band *= 1. - .92 * (1. - smoothstep(.014, .026, abs(r - gaps.x))) * step(.5, gaps.x);
	band *= 1. - .6 * (1. - smoothstep(.004, .011, abs(r - gaps.y)));
	float u = dot(p, sun), dark = u < 0. ? smoothstep(.97, 1.04, length(p - sun * u)) : 1., behind = pow(max(0., dot(d, sun)), 6.);
	vec3 c = mix(deep, pale, smoothstep(.2, .8, g_noise(vec2(r * 17., seed + 8.)))) * (.05 + .9 * dark) * (1. + 1.2 * behind);
	ALBEDO = seen(c);
	ALPHA = clamp(band, 0., 1.) * strength * (1. - hid);
}
