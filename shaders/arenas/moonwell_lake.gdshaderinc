// The lake at night: dark and clear, with stones and light on its ground near the shore; a mirror for the moon, the far bank and the lanterns.
// MIRROR: it also shows what stands behind it, from the picture itself.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/heaven.gdshaderinc"
#include "res://shaders/shore.gdshaderinc"
uniform vec3 deep : source_color = vec3(.024, .125, .184);
uniform vec3 shoal : source_color = vec3(.114, .4, .45);
uniform vec3 bank : source_color = vec3(.063, .2, .235);
uniform vec3 foam : source_color = vec3(.85, .95, .95);
uniform vec3 lamp_tone : source_color = vec3(1., .69, .4);
uniform vec3 lamps[8];
uniform float rise = .16;
#ifdef MIRROR
uniform sampler2D seen : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D distances : hint_depth_texture, repeat_disable, filter_nearest;
#endif
varying vec3 at;
varying vec3 eye;

void vertex() {
	at = VERTEX;
	eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz;
}

float swell(vec2 q) {
	return g_noise(q * .13 + vec2(arena_time * .16, -arena_time * .11)) + .35 * g_noise(q * .41 - vec2(arena_time * .23, arena_time * .19)) + .1 * g_noise(q * 1.3 + vec2(arena_time * .5, 0.));
}

void fragment() {
	vec2 q = at.xy;
	vec3 d = normalize(at - eye);
	float away = length(at - eye), far = smoothstep(60., 400., away), land = off_shore(q);
	float h0 = swell(q);
	vec2 tilt = vec2(swell(q + vec2(.3, 0.)) - h0, swell(q + vec2(0., .3)) - h0) * .1;
	float white = 0.;
	for (int i = 0; i < 2; i++) {
		vec2 v = q - feet[i].xy;
		float r = length(v), k = exp(-r / feet[i].z), w = sin(r * .55 - arena_time * 2.6 + 1.5 * g_noise(v * .1));
		tilt += v / max(r, 1.) * w * k * k * .12;
		white = max(white, smoothstep(.86, .93, w) * smoothstep(.28, .5, k) * step(.42, g_noise(v * .07 + arena_time * .1)));
		// Where it comes down it boils.
		white = max(white, smoothstep(.55, .63, exp(-r / feet[i].z * 2.2) + .42 * (g_noise(v * .24 - v / max(r, 1.) * arena_time * 1.3) - .5)));
	}
	tilt *= mix(1., .45, far);
	vec3 n = normalize(vec3(-tilt, 1.)), r = reflect(d, n);
	r.z = abs(r.z) + .004;
	r = normalize(r);
	float mirrored = .04 + .96 * pow(1. - max(0., -dot(d, n)), 3.6);

	// The ground under the water, seen bent: pale stones near the shore, and the net of moonlight that the waves cast on them.
	vec2 g = q + tilt * 14. - d.xy / max(.25, -d.z) * clamp(land * .06, 0., 1.4);
	float depth = clamp(land / 11., 0., 1.);
	float stones = g_noise(g * .55) * .6 + g_noise(g * 1.7) * .4;
	float a = abs(g_noise(g * .3 + arena_time * .2) - g_noise(g * .34 - arena_time * .17 + 5.)), net = pow(1. - min(1., a * 3.4), 4.);
	vec3 under = mix(shoal * (.75 + .5 * smoothstep(.45, .55, stones)), deep, smoothstep(0., 1., depth)) + shoal * net * .8 * (1. - depth) * (1. - far);

	// Sky, moon and the dark line of the far bank.
	vec3 sky = heaven(r);
	float az = atan(r.y, r.x), hill = rise * (.55 + .9 * g_noise(vec2(az * 4. + 9., 2.)) + .22 * g_noise(vec2(az * 21., 5.)));
	sky = mix(bank, sky, smoothstep(hill - .006, hill + .006, r.z));
	sky += vec3(.72, .9, 1.) * smoothstep(.9962, .9972, dot(r, sun)) * .9;
#ifdef MIRROR
	{
		vec3 p = VERTEX, way = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(r, 0.)).xyz);
		float unit = length(MODEL_MATRIX[0].xyz), last = 0., t = 5. * unit * (1. + .3 * fract(52.98 * fract(dot(FRAGCOORD.xy, vec2(.067, .0058)))));
		for (int i = 0; i < 18; i++) {
			vec3 s = p + way * t;
			vec4 c = PROJECTION_MATRIX * vec4(s, 1.);
			vec2 uv = c.xy / c.w * .5 + .5;
			if (c.w <= 0. || uv.x < 0. || uv.x > 1. || uv.y < 0. || uv.y > 1.) break;
			vec4 b = INV_PROJECTION_MATRIX * vec4(uv * 2. - 1., textureLod(distances, uv, 0.).r, 1.);
			float behind = b.z / b.w - s.z;
			if (behind > 0. && behind < (t - last) * 1.6 + 2. * unit) {
				vec2 e = smoothstep(vec2(0.), vec2(.12), uv) * smoothstep(vec2(0.), vec2(.12), 1. - uv);
				sky = mix(sky, textureLod(seen, uv, 0.).rgb, e.x * e.y);
				break;
			}
			last = t;
			t *= 1.27;
		}
	}
#endif
	vec3 c = mix(under, sky, clamp(mirrored, 0., 1.) * .9);
	// A road of moonlight, broken into flakes.
	{
		vec2 m = normalize(sun.xy), v = q - eye.xy;
		float side = abs(v.x * m.y - v.y * m.x) / max(12., dot(v, m)), flake = g_noise(vec2(dot(q, vec2(m.y, -m.x)) * .35, dot(q, m) * 1.1 - arena_time * .5));
		c += vec3(.55, .72, .85) * smoothstep(.62, .68, flake) * exp(-side * side * 26.) * step(0., dot(v, m)) * .7;
	}
	// The floating lanterns stand on their heads in it, drawn out by the ripples.
	{
		vec3 side = normalize(vec3(-d.y, d.x, 0.)), up = cross(side, d);
		for (int i = 0; i < 8; i++) {
			if (lamps[i].z == 0.) break;
			vec3 v = vec3(lamps[i].xy, 2. * at.z - lamps[i].z) - eye;
			float t = dot(v, d);
			vec3 w = v - d * t;
			float x = dot(w, side) + tilt.x * 46., y = dot(w, up), l = exp(-x * x / 2.25) * exp(-y * y / 58.) * smoothstep(-1.5, 1., length(lamps[i].xy - eye.xy) - length(q - eye.xy));
			c += lamp_tone * (smoothstep(.42, .5, l) * .5 + l * .35);
		}
	}
	// A line that comes and goes along the shore, and spray where the falls end.
	float line = smoothstep(.55, .4, abs(land - 1.3 - .7 * sin(arena_time * .5 + q.x * .05) - .8 * g_noise(q * .12))) * step(.38, g_noise(q * .06 + 3.));
	white = max(white, line * .55);
	c = mix(c, foam, clamp(white, 0., 1.) * .8 * (1. - .5 * far));
	ALBEDO = haze(c, -VERTEX.z * .7);
}
