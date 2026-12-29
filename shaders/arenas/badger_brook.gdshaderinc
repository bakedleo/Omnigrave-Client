// The brook beside the inn, in the measures of the full place: it runs, breaks round its stones, takes leaves along and mirrors the evening; rain falls into it.
// UV.x is the way across from its middle, UV.y the way along; COLOR.x how broad it is there, COLOR.yz the way it runs.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/heaven.gdshaderinc"
uniform sampler2D stones : filter_linear, repeat_disable;
uniform vec4 reach_ = vec4(-16., 32., -300., 660.);
uniform vec3 deep : source_color = vec3(.09, .27, .34);
uniform vec3 shoal : source_color = vec3(.29, .54, .53);
uniform vec3 bank : source_color = vec3(.17, .27, .22);
uniform vec3 foam : source_color = vec3(.86, .92, .94);
varying vec3 at;
varying vec3 eye;

void vertex() {
	at = VERTEX;
	eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz;
}

float swell(vec2 q) {
	float t = arena_time * 5.5;
	return g_noise(vec2(q.x * .34, (q.y + t) * .13)) + .5 * g_noise(vec2(q.x * .8 + 7., (q.y + t * 1.35) * .3)) + .1 * g_noise(vec2(q.x * 1.6, (q.y + t * 1.1) * .8));
}

void fragment() {
	vec2 q = UV;
	float t = arena_time * 5.5, broad = COLOR.x * 16., land = broad - abs(q.x), away = length(at - eye), far = smoothstep(250., 700., away);
	vec4 st = texture(stones, (q - reach_.xz) / reach_.yw);
	vec3 d = normalize(at - eye);
	float h0 = swell(q);
	vec2 tilt = vec2(swell(q + vec2(.4, 0.)) - h0, swell(q + vec2(0., .4)) - h0) * .3 * (1. - .75 * smoothstep(150., 500., away));
	float white = 0.;
#ifdef RINGS
	// Rain: rings that open and are carried along.
	for (int i = 0; i < 2; i++) {
		vec2 g = vec2(q.x, q.y + t * .4) / 4.6 + float(i) * 5.31, c = floor(g);
		float h = g_hash(c + float(i) * 17.), life = fract(arena_time * .8 + h * 9.);
		vec2 v = fract(g) - .5 - (vec2(g_hash(c + 2.7), g_hash(c + 8.1)) - .5) * .4;
		float r = length(v), w = r - life * .42, e = exp(-w * w * 900.) * (1. - life) * step(.4, h) * (1. - far);
		tilt += v / max(r, .01) * e * .22;
		white = max(white, e * .45);
	}
#endif
	vec3 along = normalize(vec3((COLOR.yz - .5) * 2., 0.)), across = vec3(along.y, -along.x, 0.);
	vec3 n = normalize(vec3(0., 0., 1.) - (across * tilt.x + along * tilt.y) * (1. - .6 * far)), r = reflect(d, n);
	r.z = abs(r.z) + .004;
	r = normalize(r);
	float mirrored = .05 + .95 * pow(1. - max(0., -dot(d, n)), 3.4);
	float depth = clamp(land / 9., 0., 1.);
	// Pebbles, and the net of light that the waves throw on them.
	vec2 g = q + tilt * 5.;
	float pebbles = g_noise(g * .9) * .6 + g_noise(g * 2.3) * .4, a = abs(g_noise(vec2(g.x * .5, (g.y + t * .5) * .35)) - g_noise(vec2(g.x * .55 + 5., (g.y + t * .3) * .4)));
	vec3 under = mix(shoal * (.78 + .4 * smoothstep(.45, .55, pebbles)), deep, smoothstep(.05, .95, depth)) + shoal * pow(1. - min(1., a * 3.2), 4.) * .55 * (1. - far);
	vec3 sky = heaven(r);
	float az = atan(r.y, r.x), hill = .3 * (.55 + .9 * g_noise(vec2(az * 4. + 9., 2.)) + .22 * g_noise(vec2(az * 21., 5.)));
	sky = mix(bank, sky, smoothstep(hill - .006, hill + .006, r.z));
	vec3 c = mix(under, sky, clamp(mirrored, 0., 1.) * .85);
	// Evening sun in broken flakes.
	c += vec3(1., .72, .42) * smoothstep(.955, .985, dot(r, normalize(sun + vec3(0., 0., .12)))) * step(.5, g_noise(vec2(q.x * 1.3, (q.y + t) * .7))) * .8 * (1. - .7 * far);
	// Foam: round the stones and in their wake, along the banks, and in threads down the middle.
	float froth = g_noise(vec2(q.x * .9, (q.y + t) * .42)) * .6 + g_noise(vec2(q.x * 2.2, (q.y + t * 1.2) * 1.1)) * .4;
	white = max(white, smoothstep(.0, .08, st.r * .92 - (1. - froth) * .92));
	white = max(white, smoothstep(.0, .08, st.g * .9 - (1. - froth) * .95) * .8);
	white = max(white, smoothstep(.62, .7, froth) * smoothstep(3.2, .8, land) * .75);
	white = max(white, smoothstep(.735, .77, froth) * .6 * (1. - smoothstep(180., 420., away)));
	c = mix(c, foam, clamp(white, 0., 1.) * .8 * (1. - .4 * far));
	// Leaves that ride along.
	{
		vec2 l = vec2(q.x + 1.6 * sin(q.y * .07), q.y + t * .92) / vec2(4.2, 13.), k = floor(l);
		float h = g_hash(k + 40.), s = h * 40. + arena_time * .5;
		vec2 v = (fract(l) - .5 - (vec2(g_hash(k + 51.), g_hash(k + 63.)) - .5) * .6) * vec2(4.2, 13.);
		v = vec2(v.x * cos(s) - v.y * sin(s), v.x * sin(s) + v.y * cos(s));
		float leaf = step(length(v * vec2(1., 1.9)) + .22 * abs(v.x), .78) * step(.66, h) * step(1.6, land);
		c = mix(c, mix(vec3(.72, .16, .03), vec3(.9, .45, .06), g_hash(k + 77.)), leaf);
	}
	ALBEDO = haze(c, -VERTEX.z);
}
