#include "res://shaders/place.gdshaderinc"
// Paper lanterns that people let go somewhere in the town: they rise over the roofs, drift with the wind and grow small in the dusk.
// `k`: where it starts (angle, distance), its phase and its pace. Gives the place; w is how much of it there is.
vec4 risen(vec4 k) {
	float f = fract(k.z + arena_time * .0085 * (.7 + .6 * k.w)), a = k.x, d = k.y, t = arena_time * .5 + k.z * 40.;
	vec3 p = vec3(sin(a) * d, cos(a) * d, .5 + 27. * f * (.75 + .5 * k.w) * d / 34.);
	p.xy += vec2(6. * f + .35 * sin(t) + .2 * sin(t * 2.3), 5. * f + .3 * cos(t * .8));
	// It is lit once it is clear of the roofs and chimneys.
	return vec4(p, smoothstep(4.6, 6.4, p.z) * (1. - smoothstep(.78, 1., f)));
}
