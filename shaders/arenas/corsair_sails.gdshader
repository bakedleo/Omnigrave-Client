shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// The canvas. Every sail is a grid that hangs between four corners: it fills from a straight head to a deep belly, breathes with the gusts, ripples along
// its free edges, and lets the low sun through where the cloth is single. UV is the place on the sail, UV2.x which sail.
#include "res://shaders/arenas/corsair_ship.gdshaderinc"
uniform vec3 ca[12];
uniform vec3 cb[12];
uniform vec3 cc[12];
uniform vec3 cd[12];
uniform vec3 belly[12];
// Phase, how the foot is cut, how much it ripples, and whether it bears the emblem.
uniform vec4 look[12];
uniform float fine = 1.;
varying vec2 on;
varying vec2 size;
varying flat vec3 kind;
varying vec3 n;
varying vec3 way;

vec3 spot(int i, float u, float v) {
	float a = look[i].x, wide = sin(PI * u), t = arena_time, gust = 1. + .055 * sin(t * .55 + a) + .03 * sin(t * 1.3 + a * 2.);
	vec3 p = mix(mix(ca[i], cb[i], u), mix(cd[i], cc[i], u), v);
	p += belly[i] * pow(max(0., wide), .62) * (sin(PI * .86 * pow(v, .82)) * .93 + .12 * v) * gust;
	p.z += wide * v * v * length(ca[i] - cd[i]) * look[i].y;
	float loose = .16 + 1.6 * smoothstep(.62, 0., wide) * wide + .55 * v * v * wide;
	return p + normalize(belly[i]) * smoothstep(0., .12, v) * wide * loose * look[i].z * (sin(u * 15. + v * 6. - t * 2.7 + a) * .42 + sin(v * 17. - t * 4.1 + a * 3. + u * 4.) * .3 + sin((u + v) * 31. - t * 6.3) * .1);
}

void vertex() {
	int i = int(UV2.x + .5);
	vec3 here = spot(i, UV.x, UV.y);
	float du = UV.x > .5 ? -.012 : .012, dv = UV.y > .5 ? -.012 : .012;
	vec3 m = normalize(cross(spot(i, UV.x + du, UV.y) - here, spot(i, UV.x, UV.y + dv) - here) * sign(du * dv));
	on = UV;
	size = vec2(max(length(cb[i] - ca[i]), length(cc[i] - cd[i])), length(cd[i] - ca[i]));
	kind = vec3(look[i].x, look[i].w, length(cb[i] - ca[i]) / size.x);
	VERTEX = here;
	n = m;
	way = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz - here;
}

float line(float d, float w) { float p = fwidth(d) + 1e-5; return 1. - smoothstep(w, w + p * 1.3, abs(d)); }

// A compass rose: eight points, light and dark halves, two rings.
float rose(vec2 q) {
	float r = length(q), a = atan(q.x, q.y), k = floor(a / (PI / 4.) + .5), b = a - k * PI / 4., big = mod(abs(k), 2.);
	float tall = mix(.96, .58, big), w = mix(.17, .15, big), x = r * sin(b), y = r * cos(b), edge = w * (1. - y / tall) * step(0., y);
	float e = fwidth(r) + 1e-4, point = smoothstep(e, -e, abs(x) - edge) * smoothstep(tall, tall - e, y);
	// One half of each point is only outlined.
	point *= max(step(0., x), smoothstep(edge - .035 - e, edge - .02, abs(x)));
	float rings = max(line(r - .66, .018), line(r - .74, .009));
	return max(point, rings * (1. - smoothstep(e, -e, abs(x) - edge - .02)));
}

void fragment() {
	vec2 m = on * size;
	float side = min(on.x, 1. - on.x) * mix(kind.z, 1., on.y) * size.x, head = m.y, foot = (1. - on.y) * size.y, edge = min(side, min(head, foot)), id = kind.x;
	vec4 soft = t_noise(m * .16 + id * 7.), small = t_noise(m * 1.7 + id * 9.);
	// Frayed at the foot and the sides.
	if (min(side, foot) - .05 - .45 * small.x * small.y - .5 * smoothstep(.74, .82, t_noise(m * .33 + id * 5.).x) < 0.) discard;
	float cloth = floor(m.x / 3.1), tone = hash1(vec2(cloth, id)), u = abs(fract(m.x / 3.1) - .5) * 3.1;
	vec3 c = mix(vec3(.74, .62, .44), vec3(.87, .77, .58), .35 + .65 * tone);
	float seam = line(1.55 - u, .17), thick = seam * .7;
	c *= 1. - .1 * seam;
	c *= .93 + .1 * soft.x;
	c *= 1. - .2 * smoothstep(7., 0., foot) * soft.y;
	// Two bands to reef it by, with their short cords.
	if (kind.z > .35) for (int i = 0; i < 2; i++) {
		float y = head - size.y * (.2 + .19 * float(i)), k = line(y, .62), x = abs(fract(m.x / 2.4) - .5) * 2.4;
		thick += k * .8;
		c *= 1. - .1 * k;
		if (fine > .5) c = mix(c, vec3(.42, .31, .18), line(x - .02 + .1 * sin(y * 2. + floor(m.x / 2.4) * 4. + sin(arena_time * 1.7 + m.x)), .085) * step(-1.4, y) * step(y, 2.3) * .6);
	}
	float band = 1. - smoothstep(1.15, 1.25, edge);
	thick += band * .8;
	c *= 1. - .13 * band;
	// The rope round it, and cloth doubled at the corners.
	c = mix(c, vec3(.5, .37, .21) * (.75 + .4 * sin((m.x + m.y) * 8.)), 1. - smoothstep(.26, .36, edge));
	vec2 z = vec2(min(m.x, size.x - m.x), min(head, foot));
	float r = max(z.x, z.y) + min(z.x, z.y) * .55, k = 1. - smoothstep(4.4, 4.5, r);
	thick += k;
	c *= 1. - .09 * k;
	c *= 1. - .3 * line(r - 4.4, .05);
	// Patches from another cloth.
	for (int i = 0; i < (kind.z > .35 ? 3 : 2); i++) {
		float h = hash1(vec2(id * 3. + float(i), 4.)), g = hash1(vec2(id + float(i) * 7., 9.)), a = (h - .5) * .8;
		vec2 q = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))) * (m - vec2(.14 + .72 * h, .3 + .6 * g) * size), half_ = vec2(1.5 + 2.4 * g, 1.4 + 2. * h);
		float e = max(abs(q.x) - half_.x, abs(q.y) - half_.y), p = 1. - smoothstep(0., .08, e);
		thick += p;
		c = mix(c, mix(vec3(.62, .49, .32), vec3(.86, .77, .6), g), p * .92);
		c = mix(c, vec3(.2, .14, .09), line(e + .3, .06) * step(.5, fract((q.x + q.y) * 1.5)) * .7);
	}
	if (kind.y > .5) c = mix(c, vec3(.44, .07, .045) * (.8 + .35 * soft.x), rose((m - size * vec2(.5, .53)) / (size.y * .37) * vec2(1., -1.)) * (.7 + .25 * smoothstep(.3, .6, small.z)));

	vec3 v = normalize(way), w = normalize(n);
	if (dot(w, v) < 0.) w = -w;
	// Folds fan out from the corners.
	float ang = atan(z.y, z.x), fold = sin(ang * 23. + soft.w * 5.) * exp(-length(z) / (size.y * .32));
	w = normalize(w + vec3(fold * .16 * fine, 0., fold * .1 * fine));
	// The sun behind the cloth: warm where it is one layer thick, dark where it is doubled.
	float through = max(0., -dot(w, SUN)), toward = pow(max(0., dot(-v, SUN)), 3.);
	vec3 more = vec3(1., .62, .3) * (.16 + .7 * through + 1.15 * toward) * exp(-thick * .95) * .95 * smoothstep(0., .12, through) + vec3(1., .72, .45) * max(0., dot(w, SUN)) * .4 + vec3(.05, .045, .07);
	ALBEDO = ship_light(c, w, more);
}
