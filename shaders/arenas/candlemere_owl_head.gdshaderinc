// Its face: two pale discs with a dark rim that meet above the beak, bright brows.
#include "res://shaders/noise.gdshaderinc"
void pelt(vec3 p, inout vec3 base) {
	const vec3 dark = vec3(.11, .061, .033), cream = vec3(.871, .76, .565);
	float n = g_noise3(p * 5.) - .5, r = length(vec2(abs(p.y) - .27, p.z - .06)), front = smoothstep(.05, .14, p.x);
	base = mix(base, cream, smoothstep(.1, .3, g_noise3(p * 9.) - .45) * .4);
	base = mix(base, dark, front * smoothstep(.45, .41, r + n * .03));
	base = mix(base, cream * (1. - .22 * smoothstep(.3, .9, sin(atan(p.z - .06, abs(p.y) - .27) * 22.))), front * smoothstep(.385, .355, r + n * .03));
	base = mix(base, cream, front * smoothstep(.05, .03, abs(p.z - .30 - abs(p.y) * .75)) * step(abs(p.y), .5));
}
