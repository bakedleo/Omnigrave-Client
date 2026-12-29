// Molten rock: plates of dark crust that drift apart on a bright melt. The crust has an edge that the fire lights, it thins where fresh rock pours in
// and along the banks, and now and then a bubble bursts through it.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/shore.gdshaderinc"
uniform vec3 crust : source_color = vec3(.227, .137, .161);
uniform vec3 warm : source_color = vec3(.659, .196, .102);
uniform vec3 hot : source_color = vec3(.949, .4, .11);
uniform vec3 core : source_color = vec3(1., .753, .302);
uniform vec3 air : source_color = vec3(.553, .29, .282);
uniform float beyond = 700.;
varying vec3 at;
varying vec3 eye;

void vertex() {
	at = VERTEX;
	eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz;
}

// Seam to the next plate, and which way that lies.
vec3 plates(vec2 p, float t) {
	vec2 i = floor(p), u = fract(p), one = vec2(0.), two = vec2(0.);
	float a = 9., b = 9.;
	for (int x = -1; x < 2; x++) for (int y = -1; y < 2; y++) {
		vec2 c = vec2(float(x), float(y));
		vec2 o = c + .5 + .36 * sin(t + 6.28 * vec2(g_hash(i + c), g_hash(i + c + 17.))) - u;
		float d = dot(o, o);
		if (d < a) { b = a; two = one; a = d; one = o; } else if (d < b) { b = d; two = o; }
	}
	return vec3(sqrt(b) - sqrt(a), normalize(two - one + 1e-4));
}

void fragment() {
	float t = arena_time, away = length(at - eye), land = off_shore(at.xy), heat = .12;
	vec2 q = at.xy, d = normalize(at - eye).xy;
	float fresh = 0.;
	for (int i = 0; i < 2; i++) fresh = max(fresh, exp(-length(q - feet[i].xy) / feet[i].z));
	heat = max(max(heat, fresh), .5 * smoothstep(4.5, 1., land + 1.6 * g_noise(q * .14)));
	// A slow pulse goes out over the whole lake.
	heat += .07 * sin(t * .4 - length(q) * .03) * smoothstep(2., 9., land);
	vec2 w = q + vec2(t * .5, t * .3);
	w += 3. * vec2(g_noise(w * .11 + t * .05), g_noise(w * .11 + 9. - t * .04));
	float wide = .05 + .34 * heat + .09 * (g_noise(q * .03 - t * .03) - .5);
	vec3 v = plates(w * .085, t * .16);
	float s = v.x / max(.02, wide), near = 1. - smoothstep(60., 220., away);
#ifdef DEEP
	// The melt lies lower than the crust: what the eye sees in the gap is further along its way.
	float s_low = near > 0. ? plates((w + d * 1.1) * .085, t * .16).x / max(.02, wide) : s;
#else
	float s_low = s;
#endif
	float fine = plates(w * .23 + 4., t * .2).x;
	float tone = g_noise(w * .16 + 7.), grain = g_noise(w * .9) * .6 + g_noise(w * 2.3) * .4;
	vec3 c = crust * (.8 + .45 * smoothstep(.45, .5, tone)) * mix(1., .72 + .56 * grain, near);
	// Wrinkles, pressed together toward the edge of each plate.
	float fold = sin(s * 9. + 5. * g_noise(w * .3));
	c *= 1. + .16 * near * smoothstep(.2, .7, fold) * smoothstep(3.8, 1.8, s);
	c = mix(c, warm, smoothstep(.05, .035, fine) * smoothstep(1.5, 1.6, s) * .8);
	c = mix(c, warm, smoothstep(1.55, 1.45, s));
	// The melt runs in the gaps.
	float run = g_noise(w * .5 + vec2(t * .9, -t * .7)) * .6 + g_noise(w * 1.3 - vec2(t * 1.2, t)) * .4;
	float gap = smoothstep(1.05, .95, s), bright = smoothstep(.42, .34, s_low * (1.25 - .5 * run));
	c = mix(c, hot * (.82 + .4 * run), gap);
	c = mix(c, core * (1. + .5 * near), bright * gap);
	// The far wall of the gap stands in shade, the near one is hidden.
	c *= 1. - .3 * near * gap * (1. - bright) * smoothstep(.75, 1., s) * max(0., dot(v.yz, d));
	// Bubbles: they swell, burst, and leave a ring.
	vec2 cell = floor(q / 21.), in_ = fract(q / 21.) - .5;
	float seed = g_hash(cell), clock = t * (.09 + .06 * seed) + seed * 9., f = fract(clock), r = length((in_ - .55 * (vec2(g_hash(cell + floor(clock)), g_hash(cell + floor(clock) + 5.)) - .5)) * 21.);
	if (land > 3. && near > 0.) {
		float grow = smoothstep(0., .22, f), size = 1.9 * grow * (.5 + seed), after = (f - .24) * 26.;
		if (f < .24) { c = mix(c, mix(hot, core, smoothstep(.2, 1., grow) * smoothstep(size, 0., r)) * 1.1, smoothstep(size, size * .9, r) * near); }
		else c = mix(c, core * 1.2, smoothstep(.6, 0., abs(r - 1.4 - after * .35)) * exp(-after * .55) * near);
	}
	c = mix(c, core * 1.25, smoothstep(.62, .75, fresh + .2 * run));
	c = mix(c, air, .75 * smoothstep(80., beyond, away));
	ALBEDO = haze(c, -VERTEX.z * .4);
}
