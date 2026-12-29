shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// Sunlight that falls through the waves: broad shafts, each of many threads that open and close as the surface moves.
// UV: across -1 to 1, up the shaft 0 to 1. UV2: which shaft, and how wide it is. The sheets turn about their own line to face the eye.
#include "res://shaders/arenas/pearlwater_sea.gdshaderinc"
uniform vec3 lean = vec3(-.31, .378, 1.);
uniform float power = 1.;
uniform float ends = 0.;
uniform float fine = 1.;
varying float own;
varying float far;

void vertex() {
	own = UV2.x;
	vec3 at = VERTEX, eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz;
	vec3 side = normalize(cross(lean, eye - at) + vec3(1e-4, 0., 0.));
	VERTEX = at + side * UV.x * UV2.y * (1. - .3 * UV.y);
	far = length(eye - at);
}

void fragment() {
	float x = UV.x, u = UV.y, t = arena_time;
	x += .16 * sin(t * .17 + own);
	float w = .66 + .26 * sin(t * .23 + own * 2.1), body = smoothstep(w, w - .3, abs(x));
	float threads = t_noise(vec2(x * 2.6 + own * 5.3 + t * .05, t * .09 + own * 3.)).x;
	float light = .35 + .9 * smoothstep(.36, .62, threads);
	if (fine > .5) light *= .75 + .5 * smoothstep(.4, .66, t_noise(vec2(x * 7. - t * .11 + own, t * .14 + u * .35)).y);
	light *= body * (.05 + .12 * smoothstep(0., .9, u)) * (.75 + .25 * sin(t * .4 + own * 1.7)) * smoothstep(0., .08, u);
	light *= mix(1., (1. - smoothstep(.45, 1., u)), ends);
	light *= smoothstep(6., 22., far);
	ALBEDO = vec3(.38, .8, .78) * light * power;
}
