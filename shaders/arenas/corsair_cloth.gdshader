shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// Cloth with a picture on it that hangs from a line (KIND 0: the crew's washing) or streams from a pole (KIND 1: the flag).
// UV2 is the place on its own piece; COLOR.r a phase, COLOR.g how long it hangs.
#include "res://shaders/arenas/corsair_ship.gdshaderinc"
uniform sampler2D map : source_color, filter_linear_mipmap_anisotropic;
uniform int kind = 0;
// Along the line.
uniform vec2 line = vec2(0., 1.);
varying vec3 n;

float swing(vec2 q, float a) {
	float r = q.y, t = arena_time, gust = .75 + .35 * sin(t * .6 + a * .3) + .15 * sin(t * 1.7 + a);
	return r * r * (1.5 * gust + .35 * sin(t * 2.1 + a)) + (.12 + .3 * r) * (sin(q.x * 13. + a * 3. + r * 1.5 + sin(t * 1.4 + a) * .5) * .6 + .35 * sin(q.x * 23. - r * 4. + a)) + .16 * r * sin(r * 8. - t * 3.4 + a + q.x * 3.);
}
float stream(vec2 q) {
	float t = arena_time;
	return smoothstep(0., .35, q.x) * (1.5 * sin(q.x * 7.5 - t * 5.2 + q.y * .9) * (.5 + .6 * q.x) + .5 * sin(q.x * 15. - t * 8.3 - q.y * 2.) * q.x + 1.4 * q.x * sin(t * .7));
}

void vertex() {
	const float D = .02;
	if (kind == 0) {
		float a = COLOR.r * 20., h = swing(UV2, a), hu = (swing(UV2 + vec2(D, 0.), a) - h) / (D * 4.), hr = (swing(UV2 + vec2(0., D), a) - h) / (D * COLOR.g * 10.);
		vec3 off = vec3(-line.y, line.x, 0.);
		VERTEX += off * h + vec3(0., 0., .9 * COLOR.g * UV2.y * UV2.y);
		n = normalize(off - vec3(line, 0.) * hu + vec3(0., 0., hr));
	} else {
		float h = stream(UV2);
		n = normalize(vec3(1., -(stream(UV2 + vec2(D, 0.)) - h) / (D * 24.), (stream(UV2 + vec2(0., D)) - h) / (D * 15.)));
		VERTEX.x = h;
		VERTEX.z += .7 * UV2.x * sin(arena_time * 2.3 - UV2.x * 4.);
	}
}

void fragment() {
	vec4 c = texture(map, UV);
	if (c.a < .5) discard;
	vec3 v = normalize((inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz - (inverse(MODEL_MATRIX) * INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz), w = normalize(n);
	if (dot(w, v) < 0.) w = -w;
	float d = dot(w, SUN);
	ALBEDO = ship_light(c.rgb, w, vec3(1., .62, .32) * max(0., -d) * .75 + vec3(1., .72, .45) * max(0., d) * .2 + vec3(.05, .045, .07));
}
