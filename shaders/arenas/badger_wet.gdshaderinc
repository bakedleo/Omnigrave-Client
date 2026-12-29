// Standing water that drips fall into: the bucket and the puddles beside it.
// UV runs over the disc from -1 to 1; UV2 is its radius and the seconds between drops, COLOR.x the phase of the drops, COLOR.y the height they fall (in units of 60).
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec3 hearth = vec3(-40.8, 10., 0.);
varying vec3 at;

void vertex() { at = to_arena((MODEL_MATRIX * vec4(VERTEX, 1.)).xyz); }

void fragment() {
	float r = length(UV), edge = 1. + .1 * (g_noise(UV * 2.3 + at.xy * .01) - .5);
	vec2 p = UV * UV2.x, d = p / max(length(p), .01);
	float u = mod(arena_time + COLOR.x * 10., UV2.y) - sqrt(COLOR.y * 60. / 39.), l = length(p), high = 0.;
	if (u < 0.) u += UV2.y;
	float w = l - u * 1.5;
	high = cos(w * 11.) * exp(-w * w * 7.) * exp(-u * 1.3);
	// What the first ring sends back from the rim.
	float w2 = (2. * UV2.x - l) - u * 1.5;
	high += .5 * cos(w2 * 11.) * exp(-w2 * w2 * 7.) * exp(-u * 1.3);
	vec3 n = normalize(vec3(d * high * .55 + .03 * vec2(sin(arena_time * 1.3 + p.y * 3.), cos(arena_time * 1.1 + p.x * 3.)), 1.)), v = normalize(at - to_arena(CAMERA_POSITION_WORLD)), m = reflect(v, n);
	float f = .06 + .94 * pow(1. - max(0., -dot(v, n)), 4.);
	// The room upside down in it: dark beams, warm walls, the lamps.
	vec3 c = mix(vec3(.03, .09, .11), vec3(.16, .15, .13) * (.7 + .6 * step(.5, fract(m.x * 2.2 + .2))), clamp(f + .1, 0., 1.));
	c += vec3(1., .62, .26) * (smoothstep(.985, .992, dot(m, normalize(vec3(20., 2., 20.) - at))) + smoothstep(.97, .985, dot(m, normalize(hearth - at))) * .8);
	c = mix(c, vec3(.75, .88, .95), smoothstep(.28, .4, high) * .75);
	ALBEDO = c;
	ALPHA = (1. - smoothstep(edge * .86, edge * .9, r)) * .94;
}
