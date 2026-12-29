shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Small screens of green, amber and blue light. INSTANCE_CUSTOM: what they show, colour, seed, width over height.
// 0 a pulse, 1 bars, 2 a map of orbits, 3 rows of text, 4 a scope that sweeps, 5 a turning globe of lines.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
varying flat vec4 look;
varying vec2 size;

void vertex() {
	look = INSTANCE_CUSTOM;
	size = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz));
}

float line(float d, float w, float px) { return 1. - smoothstep(w, w + px * 1.3, abs(d)); }

float show(vec2 on, vec2 p, float px) {
	float t = arena_time, seed = look.z * 31., kind = floor(look.x + .5), r = length(p) * 2.;
	vec2 g = abs(fract(p * 6.) - .5) / 6.;
	float v = .11 * max(1. - smoothstep(0., px * 1.3, .0833 - g.x), 1. - smoothstep(0., px * 1.3, .0833 - g.y));
	if (kind < .5) {
		// A heart that beats; behind the bright point the trace fades.
		float x = on.x * 3., run = fract(t * .16 + seed), b = fract(x) - .5, y = exp(-b * b * 700.) * .34 - exp(-(b - .06) * (b - .06) * 900.) * .17 + exp(-(b + .2) * (b + .2) * 300.) * .05 + .012 * sin(on.x * 60. + t * 9.);
		float behind = fract(run - on.x), k = exp(-behind * 2.1);
		v += line((p.y + .05 - y) * .55, .008, px) * (.18 + 1.1 * k) + exp(-length(vec2((on.x - run) * 3., (p.y + .05 - y) * 2.)) * 24.);
	} else if (kind < 1.5) {
		float i = floor(on.x * 10.), f = fract(on.x * 10.), h = .14 + .72 * g_noise(vec2(i * 3.7 + seed, t * .8)), top_ = .14 + .72 * max(g_noise(vec2(i * 3.7 + seed, t * .8 - .4)), g_noise(vec2(i * 3.7 + seed, t * .8 - .8)));
		float in_ = step(.16, f) * step(f, .84), block = step(.25, fract(on.y * 16.));
		v += in_ * block * step(.08, on.y) * step(on.y, h) * (.55 + .6 * on.y / h) + in_ * step(abs(floor(on.y * 16.) - floor(max(top_, h) * 16.) - 1.), .1) * .9;
	} else if (kind < 2.5) {
		v += 1. - smoothstep(.13, .15 + px, r);
		for (int i = 1; i < 4; i++) {
			float k = float(i), a = .24 + k * .2, w = t * .7 / k + seed * k;
			vec2 c = vec2(cos(w), sin(w)) * a;
			float back = mod(w - atan(p.y, p.x), TAU);
			v += line(r - a, .004, px * 2.) * (.28 + .8 * exp(-back * 1.1)) + 1. - smoothstep(.05, .075, length(p * 2. - c));
		}
	} else if (kind < 3.5) {
		float roll = t * .9, y = on.y * 11. - fract(roll), row = floor(y) - floor(roll), f = fract(y), len = .25 + .68 * g_hash(vec2(row, seed)), x = floor(on.x * 26.);
		v = step(.28, f) * step(f, .76) * step(.05, on.x) * step(on.x, len) * step(.28, g_hash(vec2(x, row) + seed)) * (.5 + .6 * g_hash(vec2(x, row) + 2.)) * step(on.y, .96);
		v += step(1., on.y * 11.) * 0. + step(on.y, .09) * step(.03, on.y) * step(.05, on.x) * step(on.x, .09) * step(.5, fract(t * 1.4)) * 1.2;
	} else if (kind < 4.5) {
		float a = atan(p.y, p.x), sweep = fract((a - t * .8) / TAU), in_ = step(r, .92);
		v = v * in_ + line(r - .92, .012, px * 2.) * .8 + (line(r - .6, .003, px * 2.) + line(r - .3, .003, px * 2.)) * .32 + in_ * (pow(sweep, 7.) * .5 + .05);
		for (int i = 0; i < 5; i++) {
			float k = float(i), b = g_hash(vec2(k, seed)) * TAU + t * .02 * (k - 2.), q = .25 + .6 * g_hash(vec2(k + 5., seed));
			v += (1. - smoothstep(.02, .05, length(p * 2. - vec2(cos(b), sin(b)) * q))) * pow(fract((b - t * .8) / TAU), 2.5) * 1.3;
		}
	} else {
		float z = sqrt(max(0., .72 - r * r)), in_ = step(r, .8485);
		vec3 n = vec3(p * 2., z) / .8485;
		n = vec3(n.x, n.y * .93 - n.z * .37, n.y * .37 + n.z * .93);
		float lon = atan(n.x, n.z) + t * .35, lat = asin(clamp(n.y, -1., 1.)), w = .035 / max(.3, n.z);
		v += in_ * (line(abs(fract(lon / TAU * 12.) - .5) - .5, w, px * 9.) + line(abs(fract(lat / PI * 7.) - .5) - .5, .035, px * 9.)) * .45 + line(r - .8485, .01, px * 2.) * .9;
		v += in_ * smoothstep(.52, .56, g_noise(vec2(cos(lon), sin(lon)) * 2.2 + lat * 2. + seed)) * .32;
	}
	return v;
}

void fragment() {
	vec2 on = vec2(UV.x, 1. - UV.y), p = (on - .5) * vec2(size.x / size.y, 1.);
	float px = max(fwidth(p.x), fwidth(p.y)), v = show(on, p, px);
	// Bent glass: darker at the rim, a soft band that wanders down, fine lines while one is near enough to see them.
	float rim = min(min(on.x, 1. - on.x), min(on.y, 1. - on.y)), edge = smoothstep(0., .1, rim), fine = 1. - smoothstep(.006, .016, px);
	float lines = 1. - fine * .16 * (.5 + .5 * cos(on.y * 380.)), wander = .06 * smoothstep(.12, 0., abs(fract(on.y + arena_time * .13 + look.z) - .5));
	vec3 tint = look.y < .5 ? vec3(.24, 1., .50) : look.y < 1.5 ? vec3(1., .55, .13) : vec3(.34, .68, 1.);
	v = v * lines + wander;
	ALBEDO = (tint * (.045 + min(v, 1.25)) + vec3(.55) * max(0., v - .85) * .6) * (.3 + .7 * edge);
}
