shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// Gulls ride the wind about the masts: long wings in two joints that beat, then glide. The nose is at -y. UV2 is how far out on the wing and which side
// (0 for the body); INSTANCE_CUSTOM the round, the height, the pace and the phase.
#include "res://shaders/arenas/corsair_ship.gdshaderinc"
uniform float big = 1.25;
uniform vec3 middle = vec3(0., 45., 0.);
varying vec3 n;
varying vec3 way;
varying vec3 tint;

vec3 turned(vec3 p, float a) { float s = sin(a), c = cos(a); return vec3(p.x * c + p.z * s, p.y, p.z * c - p.x * s); }

void vertex() {
	float t = arena_time, r = INSTANCE_CUSTOM.x, pace = INSTANCE_CUSTOM.z, ph = INSTANCE_CUSTOM.w, a = t * pace + ph, side = UV2.y;
	vec3 p = VERTEX, m = NORMAL;
	if (side != 0.) {
		float beats = max(0., sin(t * .45 + ph)), f = t * 7.5 + ph, inner = .16 + beats * .55 * sin(f), outer = -.3 + beats * .5 * sin(f - 1.), out_ = abs(p.x), j = 2.05;
		// The hand turns about the wrist, then the whole wing about the shoulder.
		vec3 q = vec3(out_, p.yz), w = vec3(m.x * side, m.yz);
		if (out_ > j) { q = turned(q - vec3(j, 0., 0.), -outer) + vec3(j, 0., 0.); w = turned(w, -outer); }
		q = turned(q, -inner);
		w = turned(w, -inner);
		p = vec3((q.x + .2) * side, q.y - .2, q.z + .16);
		m = vec3(w.x * side, w.yz);
	}
	float lean = -.32 * sign(pace), turn = a + (pace > 0. ? PI : 0.), c = cos(turn), s = sin(turn);
	p = turned(p, lean);
	m = turned(m, lean);
	p = vec3(p.x * c - p.y * s, p.x * s + p.y * c, p.z);
	n = vec3(m.x * c - m.y * s, m.x * s + m.y * c, m.z);
	VERTEX = middle + vec3(cos(a) * r * 1.1, sin(a) * r, INSTANCE_CUSTOM.y + 5. * sin(t * .3 + ph)) + p * big;
	way = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz - VERTEX;
	tint = COLOR.rgb * COLOR.rgb;
}

void fragment() {
	vec3 w = normalize(n);
	if (dot(w, way) < 0.) w = -w;
	float s = dot(w, SUN);
	ALBEDO = tint * mix(vec3(.55, .57, .68), vec3(1.02, .96, .86), smoothstep(-.02, .02, s - .02));
}
