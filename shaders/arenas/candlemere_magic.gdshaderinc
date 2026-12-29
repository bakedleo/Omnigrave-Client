// Light and small magic, each a MultiMesh of plain squares turned here (Site.Specks): SHAFT (moonlight through a window), DUST (what floats in it),
// SPARK (the trail behind each paper bird), STAR (one that falls over the lake), MIST (on the water), STEAM.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/arenas/candlemere_flight.gdshaderinc"
uniform vec3 tone : source_color = vec3(1.);
uniform vec3 toward = vec3(0., 0., 1.);
uniform float power = 1.;
varying float full;
varying vec4 more;

void vertex() {
	vec3 p = to_arena(MODEL_MATRIX[3].xyz), v;
	vec2 on = VERTEX.xy;
	float unit = length(MODEL_MATRIX[0].xyz), t = arena_time;
	more = INSTANCE_CUSTOM;
	full = 1.;
#ifdef SHAFT
	// From the glass inwards; x: how long, y: half the width, z: half the height of the window.
	vec3 side = vec3(1., 0., 0.), high_ = normalize(cross(toward, side));
	vec3 eye = to_arena(CAMERA_POSITION_WORLD), wide = normalize(cross(toward, eye - p));
	float w = abs(dot(wide, side)) * more.y + abs(wide.z) * more.z * .8;
	p += toward * (on.y + .5) * more.x + wide * on.x * 2. * w;
	v = (VIEW_MATRIX * vec4(to_godot(p), 1.)).xyz;
#endif
#ifdef DUST
	p += vec3(sin(t * .13 + more.x * 40.) * 2.4, cos(t * .11 + more.y * 40.) * 2., sin(t * .09 + more.z * 40.) * 1.6);
	full = smoothstep(.2, .9, sin(t * (.5 + more.y) + more.x * 60.) * .5 + .5);
	v = (VIEW_MATRIX * vec4(to_godot(p), 1.)).xyz + vec3(on * (.10 + .12 * more.z), 0.);
#endif
#ifdef SPARK
	// x: which bird, y: how long ago it was here (0 to 1), z: its own number.
	float ago = fract(more.y + t * .24), when = t - ago * 4.2;
	p = to_arena((MODEL_MATRIX * vec4(flight(more.x, when), 1.)).xyz) + unit * wing_ * (vec3(g_noise(vec2(more.z * 90., when)), g_noise(vec2(more.z * 70., when + 5.)), g_noise(vec2(more.z * 50., when + 9.))) - .5 - vec3(0., 0., ago * ago * 1.4)) * (.4 + 1.6 * ago);
	full = (1. - ago) * smoothstep(0., .04, ago) * (.55 + .45 * sin(t * 9. + more.z * 80.));
	v = (VIEW_MATRIX * vec4(to_godot(p), 1.)).xyz + vec3(on * unit * wing_ * (.18 + .34 * more.w) * (1. - .5 * ago), 0.);
#endif
#ifdef STAR
	float beat = t / 13. + more.x, n = floor(beat), f = fract(beat) * 13.;
	vec2 way = normalize(vec2(g_hash(vec2(n, 7.)) < .5 ? 1. : -1., -.28 - .3 * g_hash(vec2(n, 3.))));
	p += unit * vec3((g_hash(vec2(n, 1.)) - .5) * 1100., 0., 260. + 420. * g_hash(vec2(n, 2.)));
	full = smoothstep(0., .15, f) * (1. - smoothstep(.6, 1.2, f));
	v = (VIEW_MATRIX * vec4(to_godot(p), 1.)).xyz + vec3((way * (on.x * 240. + f * 560.) + vec2(-way.y, way.x) * on.y * 6.) * unit * step(.001, full), 0.);
#endif
#ifdef MIST
	vec3 eye = to_arena(CAMERA_POSITION_WORLD), wide = normalize(vec3(eye.y - p.y, p.x - eye.x, 0.));
	p.x += unit * 30. * sin(t * .02 + more.z * 6.);
	p += (wide * on.x * more.x + vec3(0., 0., (on.y + .5) * more.y)) * unit;
	full = more.w * smoothstep(60., 200., length(eye - p) / unit);
	v = (VIEW_MATRIX * vec4(to_godot(p), 1.)).xyz;
#endif
#ifdef STEAM
	float f = fract(t * .16 + more.x);
	p += unit * vec3(sin(t * .5 + more.x * 9.) * .5 * f, cos(t * .4 + more.x * 7.) * .3 * f, f * 4.2) * more.y;
	full = smoothstep(0., .2, f) * (1. - smoothstep(.4, 1., f));
	v = (VIEW_MATRIX * vec4(to_godot(p), 1.)).xyz + vec3(on * unit * more.y * (.7 + 1.8 * f), 0.);
#endif
	VERTEX = v;
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	vec2 u = UV * 2. - 1.;
	float r = length(u), s = max(0., 1. - r), a = 0.;
	vec3 c = tone;
#ifdef SHAFT
	float strand = .4 + .6 * g_noise(vec2(u.x * 4. + more.w * 9. + arena_time * .04, arena_time * .06));
	a = pow(max(0., 1. - u.x * u.x), 1.5) * strand * smoothstep(0., .06, 1. - UV.y) * smoothstep(0., .75, UV.y);
#endif
#ifdef DUST
	a = s * s * full;
#endif
#ifdef SPARK
	vec2 q = abs(u);
	a = (s * s * s * .6 + (exp(-q.x * 26. - q.y * 3.6) + exp(-q.y * 26. - q.x * 3.6)) * step(r, 1.) * (1. - r)) * full;
	c = mix(tone, vec3(1., .97, .84), smoothstep(.3, .0, r));
#endif
#ifdef STAR
	a = pow(UV.x, 3.) * (1. - smoothstep(.2, 1., abs(u.y) / max(.05, UV.x))) * full;
#endif
#ifdef MIST
	vec2 q = vec2(u.x * more.x * .012 + arena_time * .02 + more.z * 7., u.y * 1.2 - arena_time * .01);
	a = smoothstep(.30, .75, g_noise(q) * .6 + g_noise(q * 2.3 + 5.) * .3 + g_noise(q * 5.1) * .1) * pow(max(0., 1. - u.x * u.x), 1.5) * smoothstep(0., .35, 1. - UV.y) * smoothstep(0., .5, UV.y) * full;
#endif
#ifdef STEAM
	a = smoothstep(.35, .6, s + .35 * g_noise(u * 1.8 + more.x * 9. - vec2(0., arena_time * -.4))) * .5 * full;
#endif
	ALBEDO = c * power;
	ALPHA = clamp(a * (1. - hazy * .85 * smoothstep(arena_haze_way.x, arena_haze_way.y, -VERTEX.z * .6)), 0., 1.);
}
