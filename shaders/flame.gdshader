shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Fire with a body: tongues that lick, bend, tear off and shrink away, in three flat tones.
// Each instance: its foot is the origin; INSTANCE_CUSTOM is width, height, seed and which torn piece (0: none); COLOR the middle of its whole fire and its width.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec3 core = vec3(1., .87, .43);
uniform vec3 mid = vec3(1., .44, .045);
uniform vec3 edge = vec3(.87, .1, .013);
varying vec3 n;
varying vec3 to;
varying vec3 middle;
varying vec2 way_;

vec3 tongue(float a, float u, float t, float h, float w, float seed) {
	float r = w * pow(max(0., sin(3.14159 * pow(clamp(u * .94 + .06, 0., 1.), .62))), .85) * (1. + .16 * sin(a * 2. + u * 5. - t * 2.6 + seed) + .07 * sin(a * 3. - u * 6. + t * 3.3));
	vec2 lean = (vec2(g_noise(vec2(u * 1.3 - t * .8, seed)), g_noise(vec2(u * 1.3 - t * .8, seed + 31.))) - .5) * w * 3.2 * u * u + vec2(sin(t * 1.7 + seed - u * 3.), cos(t * 1.4 + seed * 2. - u * 3.)) * w * .3 * u;
	return vec3(cos(a) * r + lean.x, sin(a) * r + lean.y, u * h);
}

void vertex() {
	float w = INSTANCE_CUSTOM.x, seed = INSTANCE_CUSTOM.z, torn = INSTANCE_CUSTOM.w, t = arena_time * 1.35 + seed, h = INSTANCE_CUSTOM.y * (.82 + .36 * g_noise(vec2(t * 1.3, seed * 3.))), k = 1.;
	vec3 foot = to_arena(MODEL_MATRIX[3].xyz);
	middle = COLOR.xyz;
	way_.y = COLOR.w;
	if (torn > .5) {
		float life = fract(arena_time * .42 + torn / 3. + seed * .13);
		k = smoothstep(0., .15, life) * (1. - smoothstep(.45, 1., life));
		foot += vec3((g_noise(vec2(t * .6, seed)) - .5) * w * 5., (g_noise(vec2(t * .6, seed + 9.)) - .5) * w * 5., life * INSTANCE_CUSTOM.y * 2.4);
	}
	float a = UV.x, u = UV.y;
	vec3 p = tongue(a, u, t, h, w, seed), q = tongue(a + .12, u, t, h, w, seed) - tongue(a - .12, u, t, h, w, seed), v = tongue(a, min(1., u + .04), t, h, w, seed) - tongue(a, max(0., u - .04), t, h, w, seed);
	n = cross(q, v);
	if (dot(n, n) < 1e-9) n = vec3(0., 0., u > .5 ? 1. : -1.);
	vec3 at = foot + p * k;
	to = to_arena(CAMERA_POSITION_WORLD) - at;
	way_.x = at.z - middle.z;
	VERTEX = to_godot(at);
	MODELVIEW_MATRIX = VIEW_MATRIX;
}

void fragment() {
	vec3 d = normalize(to);
	vec2 e = normalize(to.xy + 1e-5), c0 = middle.xy - to_arena(CAMERA_POSITION_WORLD).xy;
	float f = max(0., dot(normalize(n), d)), off = abs(e.x * c0.y - e.y * c0.x) / (way_.y * .5), k = 1.02 - off * .62 - way_.x / way_.y * .5 + .22 * (f - .6);
	vec3 c = mix(edge, mid, smoothstep(.13, .16, k));
	ALBEDO = mix(c, core, smoothstep(.6, .63, k));
}
