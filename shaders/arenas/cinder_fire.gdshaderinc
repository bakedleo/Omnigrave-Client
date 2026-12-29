// Fire that lies on something: STREAM (what runs down the mountain; UV across and along) and FLOOR (what shows through the joints of the paving).
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
varying vec3 at;
void vertex() { at = VERTEX; }

void fragment() {
	float t = arena_time;
	vec3 c;
#ifdef STREAM
	float x = UV.x, k = UV.y, ragged = .3 * (g_noise(vec2(k * 34. - t * .16, x + 7.)) - .5), e = abs(x) + ragged;
	if (e > 1. || e > 4. * (1.02 - k)) discard;
	float run = g_noise(vec2(x * 1.7 + UV2.x * 7., k * 26. - t * .5)) * .65 + g_noise(vec2(x * 4. + 3., k * 70. - t * 1.1)) * .35;
	c = mix(vec3(1., .5, .1), vec3(.87, .05, .004), smoothstep(.34, .62, e + .5 * (run - .5)));
	c = mix(c, vec3(1.15, .86, .4), smoothstep(.62, .7, run + .3 * (1. - k)) * smoothstep(.6, .3, e));
	c = mix(c, vec3(.56, .045, .04), smoothstep(.5, 1., k) * .75);
#else
	float n = g_noise(at.xy * .11 + vec2(t * .05, 0.)) * .7 + g_noise(at.xy * .3 - t * .07) * .3;
	c = mix(vec3(.018, .012, .02), vec3(.62, .12, .02), smoothstep(.5, .58, n));
	c = mix(c, vec3(1., .42, .08), smoothstep(.62, .68, n));
#endif
	ALBEDO = c;
}
