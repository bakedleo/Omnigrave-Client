// Window glass on a wet evening: drops that sit, drops that run and leave a trail, breath on the corners, and the fire of the room in it.
// UV is the place on the pane in units, UV2 the pane's size. LENS: each drop bends what is behind it.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#ifdef LENS
uniform sampler2D seen : hint_screen_texture, repeat_disable, filter_linear;
#endif
uniform vec3 hearth = vec3(-40.8, 10., -1.);
varying vec3 at;
varying vec3 face;

void vertex() {
	at = to_arena((MODEL_MATRIX * vec4(VERTEX, 1.)).xyz);
	face = to_arena(normalize(mat3(MODEL_MATRIX) * NORMAL));
}

// The way a drop tilts the glass (xy) and how much of it is there (z).
vec3 bead(vec2 p, vec2 c, float r) {
	vec2 d = (p - c) / r;
	float l = dot(d, d);
	return l < 1. ? vec3(d, 1. - l * l * l) : vec3(0.);
}

void fragment() {
	vec2 p = UV + UV2 * .37, q = UV / UV2;
	vec3 drop = vec3(0.);
	// From across the room single drops are too small to see: then the running water carries it.
	float trail = 0., tiny = smoothstep(.026, .046, max(fwidth(UV.x), fwidth(UV.y)));
	// Those that sit.
	for (int i = 0; i < 2; i++) {
		float s = i == 0 ? .78 : .43;
		vec2 g = p / s + float(i) * 7.3, c = floor(g);
		float h = g_hash(c), life = fract(arena_time * .021 * (1. + h) + h * 7.);
		if (h > .62) drop += bead(g, c + .5 + (vec2(g_hash(c + 3.1), g_hash(c + 9.7)) - .5) * .5, (.12 + .17 * h) * smoothstep(0., .3, life) * smoothstep(1., .97, life)) * step(drop.z, 0.);
	}
	// Those that run: one to a lane, that stops, thinks, and goes on.
	for (int i = 0; i < 2; i++) {
		float wide = i == 0 ? .82 : 1.27, n = p.x / wide + float(i) * .37, lane = floor(n), h = g_hash(vec2(lane, float(i) * 5. + 2.)), h2 = g_hash(vec2(lane, 31. + float(i)));
		float far = UV2.y + 5., t = arena_time * (.42 + .5 * h) + h2 * 60., run = t + .9 * sin(t * 1.1) * .8 + .4 * sin(t * 2.7), y = far - mod(run * 1.5, far) - 2.5;
		float x = (fract(n) - .5) * wide - (h - .5) * .3 * wide - .09 * sin(UV.y * 2.1 + h * 40.) - .04 * sin(UV.y * 5.3 + h2 * 40.);
		drop += bead(vec2(x, (UV.y - y) * .72), vec2(0.), .11 + .05 * h2) * step(drop.z, 0.);
		float above = UV.y - y;
		trail = max(trail, (1. - smoothstep(.015, .055 + .03 * tiny, abs(x))) * step(0., above) * exp(-above * (.32 - .12 * tiny)));
		// It leaves beads behind.
		float b = floor(UV.y * 2.6);
		drop += bead(vec2(x, UV.y - (b + .5) / 2.6), vec2(0.), .055 * step(0., above) * (1. - smoothstep(2., 7., above)) * step(.35, g_hash(vec2(b, lane)))) * step(drop.z, 0.);
	}
	// Breath on the cold glass: in the lower corners, wiped by what runs.
	vec2 edge = min(q, 1. - q) * UV2;
	float mist = smoothstep(1.7, 0., min(edge.x, edge.y * .8) + .9 * g_noise(p * .8) + .35 * g_noise(p * 2.3)) * (1. - .75 * q.y) * .34;
	mist *= 1. - max(trail, drop.z);

	vec3 n = normalize(face), v = normalize(at - to_arena(CAMERA_POSITION_WORLD));
	n *= -sign(dot(n, v));
	vec3 up = vec3(0., 0., 1.), side = cross(up, n);
	n = normalize(n + (side * drop.x + up * drop.y) * .5 * drop.z + side * trail * .12);
	float shine = pow(max(0., dot(reflect(v, n), normalize(hearth - at))), drop.z > 0. ? 14. : 90.) * (.9 + .1 * sin(arena_time * 7.1) * sin(arena_time * 3.1));

	vec3 c = vec3(.42, .5, .68);
	float a = mist;
	// A drop holds the picture upside down: the sky below, the dark above.
	float inside = smoothstep(0., .25, drop.z) * (1. - .8 * tiny);
	vec3 water = mix(vec3(.62, .74, .95), vec3(.07, .13, .24), smoothstep(-.45, .55, drop.y));
#ifdef LENS
	vec3 back = textureLod(seen, SCREEN_UV - vec2(drop.x, drop.y) * vec2(.012, .02) * inside, 0.).rgb;
	water = mix(back, water, .45);
#endif
	water += vec3(.62, .7, .78) * smoothstep(.34, .16, length(drop.xy - vec2(-.32, .36))) * inside;
	c = mix(c, vec3(.6, .72, .92), step(a, trail * (.4 - .08 * tiny)));
	a = max(a, trail * (.4 - .08 * tiny));
	c = mix(c, water, inside);
	a = max(a, inside * .85);
	ALBEDO = (c * a + vec3(1., .5, .16) * shine * (.35 + inside)) / max(a, .02 + min(1., shine));
	ALPHA = clamp(max(a, .02 + shine * .6), 0., 1.);
}
