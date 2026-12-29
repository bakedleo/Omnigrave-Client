// The owl's body and wings: brown and speckled behind, a pale breast with rows of dark feather tips in front (+x).
#include "res://shaders/noise.gdshaderinc"
void pelt(vec3 p, inout vec3 base) {
	const vec3 dark = vec3(.11, .061, .033), cream = vec3(.871, .76, .565);
	float row = floor(p.z * 5.2), a = atan(p.y, p.x), n = g_noise3(p * 3.1) - .5;
	vec2 f = vec2(fract(a * 3.4 + .5 * mod(row, 2.)) - .5, fract(p.z * 5.2) - .5);
	float tip = smoothstep(.31, .25, length(vec2(f.x, f.y * .8 + f.x * f.x * 1.6)));
	float breast = smoothstep(.12, .20, p.x - .10 - .5 * abs(p.y) * step(.55, abs(p.y)) + n * .08) * smoothstep(.74, .68, abs(p.y));
	base = mix(mix(base, dark, .55 * smoothstep(.1, .3, sin(p.z * 15. + n * 3.))), cream, tip * .32);
	base = mix(base, mix(cream, dark, tip * .8), breast);
}
