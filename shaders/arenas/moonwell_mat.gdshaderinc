// The ground the cards lie on is a pond under the moon: a still middle, and round it moving water with koi that swim below the lily pads.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/stirs.gdshaderinc"
#define BENDS

const vec2 CARDS = vec2(7.8, 4.8);
const vec2 CLOTH_EDGE = vec2(8.2, 5.4);

// 0 where cards lie, 1 on the open rim.
float open_water(vec2 p) {
	vec2 q = abs(p) - CARDS;
	return smoothstep(-.12, .3, max(q.x, q.y));
}

vec2 sway(vec2 p) {
	return .015 * vec2(sin(p.y * 2.3 + arena_time * 1.9) + sin(p.y * 4.1 - arena_time * 1.3), cos(p.x * 2.1 - arena_time * 1.7) + cos(p.x * 3.7 + arena_time));
}

vec2 bend(vec2 p) {
	float free = open_water(p);
	vec2 b = free > 0. ? sway(p) * free : vec2(0.);
	b += stirred(p, 2.9, 6.).xy * .13 * (.12 + .88 * free);
	return vec2(b.x, -b.y) / (CLOTH_EDGE * 2.);
}

// One koi, its nose toward +x and 1.4 long, seen from above. rgb and how solid it is there.
vec4 koi(vec2 d, float id, float t) {
	float beat = t * (3.4 + fract(id * .37)) + id * 2.3, back = smoothstep(.45, -.8, d.x);
	d.y += .1 * sin(d.x * 4.4 + beat) * back;
	float x = d.x, y = abs(d.y), soft = fwidth(d.x) + .012;
	// Body: round nose, broad shoulders, a long narrow tail stem.
	float u = clamp((x + .46) / 1.02, 0., 1.), wide = .172 * pow(1. - u, .42) * pow(u, .62) * 1.75, body = smoothstep(soft, -soft, y - wide);
	if (x < -.46 || x > .56) body = 0.;
	vec3 white = vec3(.93, .87, .76), first, second;
	float kind = mod(id, 4.);
	if (kind < .5) { first = vec3(.93, .17, .03); second = vec3(.72, .05, .01); }
	else if (kind < 1.5) { white = vec3(.95, .5, .07); first = vec3(.98, .3, .02); second = vec3(.96, .8, .5); }
	else if (kind < 2.5) { first = vec3(.035, .045, .09); second = vec3(.95, .22, .03); }
	else { white = vec3(.97, .8, .42); first = vec3(.98, .58, .07); second = vec3(.98, .36, .06); }
	vec2 skin = vec2(x * 3.1 + id * 5.1, d.y * 4.2 + id);
	float patch_ = smoothstep(.5, .54, g_noise(skin)), spot = smoothstep(.7, .74, g_noise(skin * 1.9 + 4.));
	vec3 c = mix(mix(white, first, patch_), second, spot);
	// Rows of scales, a light along the back, a darker side.
	vec2 s = vec2(x * 30., d.y * 30.);
	s.x += .5 * mod(floor(s.y), 2.);
	float fine = 1. - smoothstep(.35, .9, fwidth(s.x));
	c *= 1. - .16 * fine * smoothstep(.3, .5, length(fract(s) - vec2(.35, .5))) * smoothstep(.34, .2, x);
	c *= mix(1.12, .62, smoothstep(.2, 1., y / max(wide, .01)));
	c += .16 * smoothstep(.028, .0, abs(d.y + .012)) * smoothstep(-.4, 0., x) * smoothstep(.5, .3, x);
	float eye = smoothstep(.026, .016, length(vec2(x - .43, y - .085)));
	c = mix(c, vec3(.01, .012, .02), eye);
	// Fins: veils that open and close, a tail that follows the stroke.
	vec2 f = vec2(x - .2, y - .1);
	float open = .75 + .18 * sin(beat * .5), ray = atan(f.y, -f.x);
	float fin = smoothstep(.3, .27, length(f * vec2(1., 1.15))) * smoothstep(.45 * open - .1, .45 * open, ray) * smoothstep(1.75 * open, 1.65 * open, ray);
	vec2 h = vec2(x + .14, y - .07);
	fin = max(fin, .8 * smoothstep(.17, .15, length(h)) * smoothstep(.3, .4, atan(h.y, -h.x)) * smoothstep(1.4, 1.3, atan(h.y, -h.x)));
	float tail_x = -.4 - x, fork = .035 + tail_x * .52, notch = tail_x * .52 - .17;
	float tail = smoothstep(0., .02, tail_x) * smoothstep(.02, -.02, y - fork) * smoothstep(-.02, .02, y - notch) * smoothstep(.42, .36, tail_x + y * .25);
	fin = max(fin, tail) * (.62 + .2 * sin((tail > .1 ? d.y / max(tail_x, .05) : ray) * 26.));
	vec3 veil = mix(white, first, kind > 1.5 && kind < 2.5 ? .25 : .45) * .9;
	return vec4(mix(veil, c, body), max(body, fin * .72));
}

// Where a place lies along the lane the koi swim, and how far to its outer side.
vec2 lane(vec2 p) {
	const float X = 7.86, Y = 5.06, R = 1.1, A = 2. * (X - R), B = 2. * (Y - R), C = 1.570796 * R;
	float turn = p.x + p.y * 1.6 < 0. ? 1. : -1.;
	bool half_ = false;
	// Halves are each other's half turn: the near side with its right corner and the right side with its far corner.
	vec2 q = p, c = vec2(X - R, Y - R);
	if (q.y > c.y || (q.x < -c.x && q.y > -c.y)) { q = -q; half_ = true; }
	float s, o;
	if (q.x > c.x && q.y < -c.y) { vec2 v = q - vec2(c.x, -c.y); s = A + atan(v.x, -v.y) * R; o = length(v) - R; }
	else if (q.x > c.x) { s = A + C + q.y + c.y; o = q.x - X; }
	else if (q.x < -c.x) { vec2 v = q + c; s = -atan(-v.x, -v.y) * R; o = length(v) - R; }
	else { s = q.x + c.x; o = -q.y - Y; }
	return vec2(half_ ? s + A + B + 2. * C : s, o);
}

void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	vec2 p = at.xy;
	vec3 stir = stirred(p, 2.9, 6.);
	glow += vec3(.028, .2, .19) * stir.z * .9;
	float free = open_water(p);
	if (free <= 0. || abs(n.z) < .5) return;
	float t = arena_time;
	vec2 w = p + sway(p) * 2.6 + stir.xy * .3;
	// Pads, petals and drawn lines are lighter than the water: what swims goes below them.
	float under = 1. - smoothstep(.055, .15, dot(base, vec3(.3, .6, .1)));
	// Light that the moving surface gathers on the ground.
	vec2 drift = vec2(t * .31, t * .22);
	float a = abs(g_noise(w * 1.5 + drift) - g_noise(w * 1.8 - drift * .9 + 7.)), b = 1.;
#ifndef LOW
	b = abs(g_noise(w * 3.1 - drift * 1.4 + 3.) - g_noise(w * 2.7 + drift + 11.));
#endif
	a = 1. - min(1., a * 2.9);
	b = 1. - min(1., b * 3.2);
	vec3 net = vec3(.022, .15, .15) * a * a * a + vec3(.03, .16, .17) * b * b * b * b * .8;
	// Koi, one every eighth of the way round.
	vec2 l = lane(w);
	const float LAP = 50.036;
	const float GAP = LAP / 6.;
	float s = l.x - t * .42, id = mod(floor(s / GAP), 6.), x = (fract(s / GAP) - .5) * GAP;
	float ease = .8 * sin(t * .23 + id * 2.1), out_ = .13 * sin(t * .31 + id * 1.7), slope = .13 * .31 * cos(t * .31 + id * 1.7) / .42;
	vec2 d = vec2(x - ease, l.y - out_ - slope * (x - ease)) * vec2(1., -1.) / (.98 + .16 * fract(id * .61));
	vec2 e = d + vec2(.03, .13);
#ifndef LOW
	if (abs(e.x) < 1. && abs(e.y) < .5) base *= 1. - .5 * koi(e, id, t).a * under * free;
#endif
	base += net * free * (.4 + .6 * under);
	if (abs(d.x) < 1. && abs(d.y) < .5) {
		vec4 k = koi(d, id, t);
		// Seen through water, which is never quite clear.
		base = mix(base, k.rgb * vec3(.46, .56, .62) + net * .8, k.a * .9 * under * free);
	}
	// A drop falls somewhere along the rim, and rings go out.
	for (int i = 0; i < 3; i++) {
		float clock = t * .21 + float(i) * .37, f = fract(clock), k = floor(clock);
		vec2 from = vec2((g_hash(vec2(k, float(i))) - .5) * 15.4, g_hash(vec2(k + 7., float(i))) > .5 ? 5.1 : -5.1);
		float r = length(p - from) - f * 1.6, k2 = sin(f * 3.14159);
		base += vec3(.05, .17, .165) * free * k2 * (exp(-90. * r * r) + .6 * exp(-140. * (r + .24) * (r + .24)));
	}
	// The moon stands ahead: it breaks into slow flecks on the far side.
	float fleck = g_noise(vec2(w.x * 2.2 + t * .1, w.y * 9. - t * .45)) * .62 + g_noise(vec2(w.x * 5. - t * .2, w.y * 17. + t * .3)) * .38;
	base += vec3(.42, .56, .62) * smoothstep(.66, .72, fleck) * exp(-p.x * p.x * .06) * smoothstep(4.75, 5.05, p.y) * under;
}
