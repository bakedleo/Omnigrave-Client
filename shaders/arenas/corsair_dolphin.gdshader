shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// Dolphins keep up with the ship and leap: each point of a body follows the same way through the air, a little after the nose, so that it bends as it goes.
// The nose is at +x, one unit is its length. INSTANCE_CUSTOM: place x and y, phase, length.
#include "res://shaders/arenas/corsair_ship.gdshaderinc"
uniform float level = -32.;
uniform float every = 4.2;
uniform float high = 30.;
// Which way they go: 0 is the ship's.
uniform float turn = 0.;
// 1 where the water stands still: a leap leads forward. Beside the ship they keep up with her, and stay.
uniform float go = 0.;
varying vec3 n;
varying vec3 own;
varying vec3 way;

float rise(float t) { float a = fract(t / every) * TAU; return high * (cos(a - PI) - .25) - 2.; }

void vertex() {
	float size = INSTANCE_CUSTOM.w, t = arena_time + INSTANCE_CUSTOM.z, fast = 85.;
	own = VERTEX;
	float d = own.x * size / fast, e = .05, z = rise(t + d), climb = (rise(t + d + e) - z) / (e * fast);
	vec3 f = normalize(vec3(0., -1., climb)), up = normalize(vec3(0., climb, 1.)), side = vec3(-1., 0., 0.);
	// The tail beats.
	float beat = .05 * smoothstep(.1, -.5, own.x) * sin(arena_time * 6. + INSTANCE_CUSTOM.z + own.x * 3.);
	mat3 about = mat3(vec3(cos(turn), sin(turn), 0.), vec3(-sin(turn), cos(turn), 0.), vec3(0., 0., 1.));
	vec3 p = vec3(1.5 * sin(t * .13), 4. * sin(t * .17) - own.x * size / sqrt(1. + climb * climb) - go * (fract(t / every) - .5) * every * fast, level + z);
	VERTEX = vec3(INSTANCE_CUSTOM.xy, 0.) + about * (p + (side * own.y + up * (own.z + beat)) * size);
	n = about * (f * NORMAL.x + side * NORMAL.y + up * NORMAL.z);
	way = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz - VERTEX;
}

void fragment() {
	vec3 w = normalize(n), v = normalize(way);
	float s = dot(w, SUN), k = smoothstep(-.02, .02, s - .02), belly = own.z + .05 * own.x + .012 * sin(own.x * 14.);
	vec3 c = vec3(.12, .2, .29);
	if (belly < .012) c = vec3(.34, .45, .52);
	if (belly < -.03) c = vec3(.8, .84, .82);
	if (length(vec2(own.x - .335, own.z - .012)) < .011) c = vec3(.01);
	vec3 o = c * mix(vec3(.55, .57, .68), vec3(1.02, .96, .86), k);
	o += (c * .4 + .25) * k * smoothstep(.93, .95, dot(w, normalize(SUN + v)));
	ALBEDO = o;
}
