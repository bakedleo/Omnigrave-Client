shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Spray, smoke, steam and dust, drawn: round puffs in two tones that grow, travel and shrink away.
// Each instance: the origin is its start, the first column its size; COLOR is the way it goes and how far it falls back, INSTANCE_CUSTOM life, wait and phase.
#include "res://shaders/place.gdshaderinc"
uniform vec3 light = vec3(1.);
uniform vec3 shade = vec3(.5);
varying float seed;
varying vec2 on;

void vertex() {
	vec3 start = to_arena(MODEL_MATRIX[3].xyz);
	float size = length(MODEL_MATRIX[0].xyz), all = INSTANCE_CUSTOM.x + INSTANCE_CUSTOM.y, t = (arena_time + INSTANCE_CUSTOM.z) / all, n = floor(t), u = fract(t) * all / INSTANCE_CUSTOM.x;
	seed = fract(sin(n * 12.9 + start.x * 3.1 + start.y) * 4375.5);
	on = VERTEX.xy;
	float grow = u < 1. ? smoothstep(0., .25, u) * (1. - smoothstep(.55, 1., u)) : 0.;
	vec3 c = start + COLOR.xyz * (1. - (1. - u) * (1. - u)) * (.7 + .6 * seed) - vec3(0., 0., COLOR.w * u * u);
	VERTEX = (VIEW_MATRIX * vec4(to_godot(c), 1.)).xyz + vec3(on * size * grow * (.7 + .6 * seed), 0.);
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	float a = atan(on.y, on.x) + seed * 6., r = length(on) * (1.13 + .1 * sin(a * 5.) + .06 * sin(a * 3. + 2.));
	if (r > 1.) discard;
	ALBEDO = haze(mix(shade, light, smoothstep(-.28, -.2, dot(on, vec2(-.55, .8)) + .12 * sin(a * 4.))), -VERTEX.z);
}
