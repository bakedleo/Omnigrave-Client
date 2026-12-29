// Its head: three dark lines over the brow, stripes on the cheeks, a cream muzzle.
#include "res://shaders/noise.gdshaderinc"
void pelt(vec3 p, inout vec3 base) {
	const vec3 dark = vec3(.397, .093, .014), cream = vec3(.922, .807, .624);
	float n = g_noise3(p * 4.) - .5, y = abs(p.y);
	base = mix(base, dark, smoothstep(.25, .45, cos(p.y * 26.)) * smoothstep(.24, .34, p.z) * step(p.z, .62) * step(y, .33) * .85);
	base = mix(base, dark, smoothstep(.35, .5, sin(p.z * 21. + n * 2.)) * smoothstep(.34, .42, y) * step(p.x, .38) * step(p.z, .3) * .8);
	base = mix(base, cream, smoothstep(.04, -.02, length(vec3((p.x - .62) * .8, p.y * .95, (p.z + .13) * 1.25)) - .33 + n * .05));
}
