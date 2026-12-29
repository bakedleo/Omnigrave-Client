#ifndef HAS_HEAVEN
#define HAS_HEAVEN
// The colour of the clear sky in a direction (arena axes), for the dome and for water and glass that mirror it.
uniform vec3 sun = vec3(0., 0., 1.);
uniform vec3 horizon = vec3(.5);
uniform vec3 low = vec3(.3);
uniform vec3 high = vec3(.2);
uniform vec3 top = vec3(.1);
uniform vec3 warm = vec3(1.);
uniform float glow = 1.;

vec3 heaven(vec3 d) {
	float up = clamp(d.z, 0., 1.), s = max(0., dot(d, sun));
	vec3 c = mix(horizon, low, smoothstep(0., .2, up));
	c = mix(c, high, smoothstep(.12, .62, up));
	c = mix(c, top, smoothstep(.5, 1., up));
	return c + warm * (pow(s, 4.) * .13 + pow(s, 40.) * .3) * glow;
}
#endif
