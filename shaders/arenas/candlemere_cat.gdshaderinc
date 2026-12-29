// The ginger cat asleep in the chair: dark bands over the back, a cream chest and belly. The head has its nose at +x.
#include "res://shaders/noise.gdshaderinc"
void pelt(vec3 p, inout vec3 base) {
	const vec3 dark = vec3(.397, .093, .014), cream = vec3(.922, .807, .624);
	float n = g_noise3(p * 2.3) - .5, band = sin(p.x * 7.6 + abs(p.y) * 1.6 + n * 4.2);
	base = mix(base, dark, smoothstep(.30, .42, band) * smoothstep(.35, .75, p.z + n * .5) * .85);
	base = mix(base, cream, smoothstep(.06, -.02, p.z - .42 - .34 * smoothstep(.7, 1.5, p.x) + n * .22));
}
