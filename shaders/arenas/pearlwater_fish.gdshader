shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// Schools of fish that go their rounds: each knows its school, and all of a school swerve one after another.
// VERTEX: a fish one unit long, nose at +x. UV: the place along it, the height; UV2.x: 1 towards the edge of a fin. INSTANCE_CUSTOM: school, phase, size, a number of its own.
#include "res://shaders/arenas/pearlwater_sea.gdshaderinc"
uniform vec4 school_at[8];
uniform vec4 school_way[8];
uniform vec3 school_body[8];
uniform vec4 school_trim[8];
uniform vec3 posts[12];
uniform int post_count = 0;
uniform float net_scale = 1.;
varying vec3 body;
varying vec3 trim;
varying float mark;
varying vec3 n;
varying vec3 at;
varying float shine;

vec3 path(int s, float t, float phase, float own) {
	vec4 home = school_at[s], way = school_way[s];
	float q = own * 6.2832, o = own - .5, a = phase + t * home.w + .1 * sin(t * .19 + float(s) * 2.);
	// A turn runs through the school from its head to its tail.
	float turn = sin(a * 3. - t * .23 + float(s)), dart = sin(t * .31 + phase * 1.7 + float(s) * 2.4);
	vec2 r = way.xy * (1. + .24 * o + .05 * turn);
	vec3 c = home.xyz + vec3(cos(a) * r.x + 3. * way.z * sin(q * 3. + t * .1), sin(a) * r.y + 3. * way.z * cos(q * 5. - t * .08), way.z * (3.4 * sin(q * 7.) + 2. * sin(a * 2.) + 1.2 * sin(t * .5 + q) + 1.6 * dart * smoothstep(.2, .9, dart)));
	for (int i = 0; i < post_count; i++) {
		vec2 d = c.xy - posts[i].xy;
		float l = max(.01, length(d)), k = posts[i].z;
		if (l < k * 2.) c.xy += d / l * (k - l * .5);
	}
	return c;
}

void vertex() {
	int s = int(INSTANCE_CUSTOM.x + .5);
	float t = arena_time, size = INSTANCE_CUSTOM.z, own = INSTANCE_CUSTOM.w, dir = sign(school_at[s].w);
	vec3 c = path(s, t, INSTANCE_CUSTOM.y, own), f = normalize(path(s, t + .3, INSTANCE_CUSTOM.y, own) - c), l = path(s, t + .9, INSTANCE_CUSTOM.y, own) - c;
	f.z *= .6;
	f = normalize(f);
	vec3 e = normalize(vec3(-f.y, f.x, 0.));
	float bank = clamp(dot(normalize(l), e) * 1.6, -.7, .7);
	vec3 u = cross(f, e);
	e = normalize(e * cos(bank) + u * sin(bank));
	u = cross(f, e);
	vec3 p = VERTEX;
	float x = UV.x, beat = t * (6. + 2. * own) + own * 31.;
	p.y += .13 * x * x * sin(beat - x * 4.) + .02 * sin(beat + 1.);
	if (UV2.x > 0. && x < .72 && abs(p.y) > .05) p.z += .05 * UV2.x * sin(t * 9. + own * 40.);
	if (school_trim[s].a > 2.5) p.yz *= vec2(.7, .52);
	p *= size;
	vec3 w = c + f * p.x + e * p.y + u * p.z;
	n = f * NORMAL.x + e * NORMAL.y + u * NORMAL.z;
	at = w;
	body = school_body[s];
	trim = school_trim[s].rgb;
	mark = school_trim[s].a;
	// A flank that catches the sun flashes.
	shine = pow(max(0., abs(dot(e, SUN))), 6.);
	VERTEX = w;
	NORMAL = n;
}

void fragment() {
	float x = UV.x, h = UV.y;
	vec3 a = body, b = trim, c = a;
	float wave = .018 * sin(h * 9.);
	if (mark > 2.5) c = mix(vec3(.62, .8, .86), vec3(.1, .24, .36), smoothstep(-.1, .1, h - .15));
	else if (mark > 1.5) c = mix(c, b, step(abs(h - .12 + .25 * x * x), .17));
	else if (mark > .5) {
		float s = min(min(abs(x - .27 + wave), abs(x - .52 + wave)), abs(x - .74));
		c = s < .042 ? b : s < .056 ? b * .12 : a;
	} else c = mix(c, b, step(h, -.35 + .2 * sin(x * 7.)));
	if (UV2.x > .02) {
		c = mix(b, a, .25 * step(.8, fract(x * 26. + h * 4.)));
		if (UV2.x > .93) c *= .62;
	} else {
		float gill = abs(length((vec2(x, h) - vec2(.06, 0.)) * vec2(1., .3)) - .19);
		if (gill < .008 && x > .1 && abs(h) < .55) c *= .6;
		vec2 q = (vec2(x, h) - vec2(.115, .2)) * vec2(1., .32);
		float e = length(q);
		if (e < .052) c = vec3(.92, .86, .68);
		if (e < .036) c = vec3(.002, .003, .007);
		if (length(q - vec2(-.01, .013)) < .011) c = vec3(1.);
		if (abs(h + .28 + (x - .02) * 3.) < .05 && x < .05) c *= .35;
		c += vec3(.35, .42, .4) * shine * step(abs(h - .1), .5) * (mark > 2.5 ? 1.6 : .5);
	}
	ALBEDO = sunk(c, normalize(n), at, -VERTEX.z, .0);
}
