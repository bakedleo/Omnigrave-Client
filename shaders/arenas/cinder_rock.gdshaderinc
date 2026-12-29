// Ash lies on every face of a rock that looks up.
#include "res://shaders/noise.gdshaderinc"
void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	float up = n.z + .1 * (g_noise(at.xy * .9) - .5);
	base *= .9 + .2 * step(.1, n.z);
	base = mix(base, vec3(0.1668, 0.1082, 0.1386) * (.86 + .28 * g_noise(at.xy * .35)), smoothstep(0.72, 0.77, up));
}
