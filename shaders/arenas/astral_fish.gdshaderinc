// A goldfish: red along the back, white-gold belly, rows of scales, a dark tip to every fin.
#include "res://shaders/noise.gdshaderinc"
void pelt(vec3 p, inout vec3 base) {
	const vec3 dark = vec3(.694, .0865, .0116), pale = vec3(1., .76, .48);
	float n = g_noise3(p * 6.) - .5, row = floor(p.x * 15.);
	base = mix(base, dark, smoothstep(.08, .2, p.z + n * .12) * .8);
	base = mix(base, pale, smoothstep(-.04, -.13, p.z + n * .1));
	vec2 f = vec2(fract(p.x * 15.), fract(p.z * 11. + .5 * mod(row, 2.)) - .5);
	base *= 1. - .22 * smoothstep(.1, .2, abs(length(vec2(f.x * .8, f.y)) - .55) * -1. + .2) * step(p.x, .2);
}
