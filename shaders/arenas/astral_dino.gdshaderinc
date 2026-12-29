// The toy dinosaur on the console: dark bands over the back, a sand-coloured belly.
#include "res://shaders/noise.gdshaderinc"
void hide(vec3 p, inout vec3 base) {
	const vec3 dark = vec3(.05, .205, .072), belly = vec3(.823, .738, .423);
	float n = g_noise3(p * 2.7) - .5;
	base = mix(base, dark, smoothstep(.25, .4, sin(p.x * 8.5 + n * 2.6 + abs(p.y) * 1.8)) * smoothstep(.55, .95, p.z - p.x * .25 + n * .3));
	base = mix(base, belly, smoothstep(.05, -.03, length(vec3((p.x - .35) * .62, p.y * 1.2, (p.z - .75) * .75)) - .46 + n * .1) * smoothstep(.18, .3, p.x + n * .1));
}
void pelt(vec3 at, inout vec3 base) {
	// It stands still, so it is given in the room's own measures.
	vec3 q = at - vec3(-24.3, 27.85, 5.2);
	hide(vec3(dot(q.xy, vec2(.74572, -1.0428)), dot(q.xy, vec2(1.0428, .74572)), q.z / .78), base);
}
