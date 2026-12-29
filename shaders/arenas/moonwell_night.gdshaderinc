// What lives in the wood at night, each a MultiMesh of plain squares turned here: FIREFLY, BEAM (moonlight between the crowns), MIST, HALO (about the
// moon), STAR (one that falls), LANTERN (paper lanterns that rise).
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec3 tone : source_color = vec3(1.);
uniform vec3 toward = vec3(0., .55, .84);
uniform float power = 1.;
varying float full;
varying vec4 more;

vec3 to_view(mat4 m, vec3 p) { return (m * vec4(p, 1.)).xyz; }

void vertex() {
	// Everything is in the place's own measures: the node's scale is all that is left of its matrix.
	vec3 home = MODEL_MATRIX[3].xyz;
	vec2 on = VERTEX.xy;
	float unit = length(MODEL_MATRIX[0].xyz), t = arena_time;
	more = INSTANCE_CUSTOM;
	full = 1.;
	vec3 p = to_arena(home), v;
#ifdef FIREFLY
	float a = more.x * 6.283, k = t * (.16 + .1 * more.y);
	p += unit * vec3(sin(k * 2.1 + a) * 5. + sin(k * 5.3 + a * 3.) * 1.4, cos(k * 1.7 + a * 2.) * 5. + sin(k * 4.1 + a) * 1.2, sin(k * 3.1 + a * 5.) * 1.6 + sin(k * 7. + a) * .4);
	// Each lights up slowly, stays a while, goes out.
	float beat = fract(t * (.11 + .07 * more.y) + more.x * 7.);
	full = smoothstep(0., .18, beat) * (1. - smoothstep(.42, .75, beat));
	v = to_view(VIEW_MATRIX, to_godot(p)) + vec3(on * unit * more.z * (.5 + .5 * full) * step(.01, full), 0.);
#endif
#ifdef BEAM
	vec3 eye = to_arena(CAMERA_POSITION_WORLD), side = normalize(cross(toward, eye - p));
	p += (toward * (on.y + .5) * more.x + side * on.x * more.y) * unit;
	// Seen along its own way a beam is nothing.
	full = more.w * (.55 + .45 * sin(t * .21 + more.z * 5.)) * smoothstep(20., 60., length(eye - p) / unit);
	v = to_view(VIEW_MATRIX, to_godot(p));
#endif
#ifdef MIST
	p.x += unit * 14. * sin(t * .031 + more.z * 6.);
	vec3 eye = to_arena(CAMERA_POSITION_WORLD), side = normalize(vec3(eye.y - p.y, p.x - eye.x, 0.));
	p += side * on.x * more.x * unit;
	p.z += (on.y + .5) * more.y * unit;
	full = more.w * (.75 + .25 * sin(t * .17 + more.z * 9.)) * smoothstep(18., 70., length(eye - p) / unit);
	v = to_view(VIEW_MATRIX, to_godot(p));
#endif
#ifdef HALO
	v = to_view(VIEW_MATRIX, to_godot(p)) + vec3(on * unit * more.x, 0.);
#endif
#ifdef STAR
	float beat = t / 19. + more.x, n = floor(beat), f = fract(beat) * 19.;
	vec2 way = normalize(vec2(1., -.35 - .3 * g_hash(vec2(n, 3.))));
	p += unit * vec3((g_hash(vec2(n, 1.)) - .5) * 1500., 0., 200. + 500. * g_hash(vec2(n, 2.)));
	full = smoothstep(0., .15, f) * (1. - smoothstep(.55, 1.1, f));
	vec2 s = way * (on.x * 260. + f * 620.) + vec2(-way.y, way.x) * on.y * 7.;
	v = to_view(VIEW_MATRIX, to_godot(p)) + vec3(s * unit * step(.001, full), 0.);
#endif
#ifdef LANTERN
	float f = fract(t * .0125 * (.8 + .4 * more.y) + more.x);
	p += unit * vec3(16. * sin(t * .09 + more.x * 20.) + 26. * f, 9. * cos(t * .07 + more.y * 9.), 210. * f);
	full = smoothstep(0., .06, f) * (1. - smoothstep(.8, 1., f));
	float lean = .1 * sin(t * .5 + more.x * 30.);
	on = mat2(vec2(cos(lean), sin(lean)), vec2(-sin(lean), cos(lean))) * on;
	v = to_view(VIEW_MATRIX, to_godot(p)) + vec3(on * unit * more.z * (.4 + .6 * full), 0.);
#endif
	VERTEX = v;
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	vec2 u = UV * 2. - 1.;
	float r = length(u), a = 0.;
	vec3 c = tone;
#ifdef FIREFLY
	float soft = max(0., 1. - r);
	a = (soft * soft * soft * .55 + smoothstep(.17, .1, r)) * full;
	c = mix(tone, vec3(1., 1., .82), smoothstep(.2, .05, r));
#endif
#ifdef BEAM
	float strand = .45 + .55 * g_noise(vec2(u.x * 3.5 + more.z * 9. + arena_time * .03, arena_time * .07));
	a = pow(max(0., 1. - u.x * u.x), 2.) * strand * smoothstep(0., .3, 1. - UV.y) * smoothstep(0., .45, UV.y) * full;
#endif
#ifdef MIST
	vec2 q = vec2(u.x * more.x * .035 + arena_time * .035 + more.z * 7., u.y * more.y * .07 - arena_time * .012);
	float n = g_noise(q) * .6 + g_noise(q * 2.3 + 5.) * .3 + g_noise(q * 5.1 - arena_time * .05) * .1;
	a = smoothstep(.28, .75, n) * pow(max(0., 1. - u.x * u.x), 1.5) * smoothstep(0., .35, 1. - UV.y) * smoothstep(0., .7, UV.y) * full;
#endif
#ifdef HALO
	float s = max(0., 1. - r);
	a = s * s * s * .5 + .1 * smoothstep(.05, 0., abs(r - .62)) * s;
#endif
#ifdef STAR
	a = pow(UV.x, 3.) * (1. - smoothstep(.2, 1., abs(u.y) / max(.05, UV.x))) * full;
#endif
#ifdef LANTERN
	// A paper drum, wider above, lit from its foot; a wide glow about it.
	vec2 p = u * 2.6;
	float wide = .6 + .13 * -p.y, body = smoothstep(.05, -.02, max(abs(p.x) - wide, abs(p.y) - .85) - .0), s = max(0., 1. - r);
	float lit = .62 + .38 * smoothstep(-.9, .9, p.y) + .08 * sin(arena_time * 5. + more.x * 40.);
	vec3 paper = mix(vec3(.93, .23, .045), vec3(1., .72, .3), lit * lit) * (1. - .22 * smoothstep(.02, .0, abs(abs(p.x) - .28)));
	a = mix(s * s * .34, 1., body) * full;
	c = mix(tone, paper, body);
#endif
	float far = -VERTEX.z * .5, seen_ = 1. - hazy * .85 * smoothstep(arena_haze_way.x, arena_haze_way.y, far);
	ALBEDO = c * power;
	ALPHA = clamp(a, 0., 1.) * seen_;
}
