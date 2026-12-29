shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, shadows_disabled, fog_disabled;
// The dome over an open scene: broad bands of colour, high streaks, heaped clouds of round billows in two tones, far land in the haze, stars.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/heaven.gdshaderinc"
uniform vec3 cloud_light = vec3(1.);
uniform vec3 cloud_shade = vec3(.4);
uniform float amount = 1.;
uniform float stars = 0.;
uniform float disc = 0.;
uniform vec3 land = vec3(.1);
uniform float far_land = 0.;
varying vec3 at;

void vertex() { at = to_arena(VERTEX); }

vec2 billow(vec2 p, float seed, float soft) {
	vec2 best = vec2(0.), c0 = floor(p);
	float top_ = -9.;
	for (int y = -2; y < 2; y++) for (int x = -1; x < 2; x++) {
		vec2 i = c0 + vec2(float(x), float(y));
		float h = g_hash(i + seed), g = g_hash(i + seed + 31.);
		vec2 c = i + vec2(.2 + .6 * h, .2 + .6 * g);
		float tall = 6.4 * pow(g_noise(vec2(c.x * .3 + seed * 3., seed)), 2.2) * smoothstep(.46, .68, g_noise(vec2(c.x * .13, seed * 5.))) - .4;
		if (c.y > tall) continue;
		float r = .62 + .5 * h;
		vec2 v = (p - c) / r;
		float d = 1. - dot(v, v);
		if (d <= 0.) continue;
		float order = -c.y * .6 + g, a = smoothstep(0., soft, d);
		if (order > top_ || best.x < .99) {
			float s = dot(normalize(vec3(v, sqrt(d))), normalize(vec3(-.55, .75, .35)));
			best = vec2(max(best.x, a), order > top_ ? mix(best.y, s, a) : best.y);
			top_ = max(top_, order);
		}
	}
	return best;
}

void fragment() {
	vec3 d = normalize(at), col = heaven(d);
	float up = max(0., d.z), an = atan(d.y, d.x), seam = smoothstep(.02, .3, 3.14159 - abs(an));
	if (stars > 0.) {
		vec2 q = d.xy / (up + .3) * 70., i = floor(q);
		float h = g_hash(i);
		col += vec3(.8, .87, 1.) * step(.975, h) * (1. - smoothstep(.03, .12, length(fract(q) - .3 - .4 * vec2(g_hash(i + 7.), g_hash(i + 3.))))) * smoothstep(.12, .5, up) * stars * (.4 + .6 * fract(h * 991.)) * (.75 + .25 * sin(arena_time * (1. + 2. * fract(h * 77.)) + h * 900.));
	}
	col = mix(col, vec3(1., .985, .93), smoothstep(.9986, .9989, dot(d, sun)) * disc);
	{
		vec2 q = d.xy / (up + .2);
		float s = g_noise(q * vec2(.7, 2.6) + vec2(arena_time * .006, 3.)), w = g_noise(q * vec2(2.1, 5.) + 5.);
		col = mix(col, cloud_light, smoothstep(.62, .84, s * .74 + w * .3) * smoothstep(.16, .34, up) * .34 * amount);
	}
	if (d.z > -.02 && d.z < .62) for (int i = 0; i < 3; i++) {
		float k = float(i), size = 27. - 7. * k;
		vec2 p = vec2(an * size * .85 + arena_time * .004 * (k + 1.), d.z * size * 1.15 / amount - .2 - .7 * k);
		p += .15 * (vec2(g_noise(p * 2.3), g_noise(p * 2.3 + 7.)) - .5) + .13 * (vec2(g_noise(p * 6.1), g_noise(p * 6.1 + 7.)) - .5);
		vec2 b = billow(p, 3. + k * 7., .05);
		float t = .5 * smoothstep(-.12, 0., b.y) + .5 * smoothstep(.42, .52, b.y);
		vec3 paint = mix(cloud_shade, cloud_light, .18 + .82 * t);
		paint = mix(paint, heaven(normalize(vec3(d.xy, .02))), (.55 - .2 * k) * (1. - smoothstep(0., .22, d.z)));
		col = mix(col, paint, b.x * seam * smoothstep(-.005, .02, d.z) * .96);
	}
	if (far_land > 0.) {
		float p = an * 5. + 8., on = seam * smoothstep(.5, .72, g_noise(vec2(p, 0.))), ridge = on * (.02 + .01 * g_noise(vec2(p * 7., 1.)) + .0035 * g_noise(vec2(p * 23., 2.)));
		col = mix(col, mix(col, land, .5), (1. - smoothstep(ridge - .0009, ridge + .0003, d.z + .0095)) * smoothstep(.0002, .0012, ridge));
	}
	ALBEDO = col;
}
