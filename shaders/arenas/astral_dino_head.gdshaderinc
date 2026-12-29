// Its head and jaw.
#include "res://shaders/noise.gdshaderinc"
void pelt(vec3 p, inout vec3 base) {
	float n = g_noise3(p * 4.) - .5;
	base = mix(base, vec3(.05, .205, .072), smoothstep(.25, .4, sin(p.x * 13. + n * 3.)) * smoothstep(.3, .45, p.z) * .9);
	base = mix(base, vec3(.823, .738, .423), smoothstep(.03, -.03, p.z + .06 + n * .06));
}
