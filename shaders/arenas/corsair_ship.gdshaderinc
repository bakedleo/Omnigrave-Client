#ifndef HAS_CORSAIR
#define HAS_CORSAIR
// What Corsair's shaders share. Places are in the ship's own measure (eight to a metre), wherever she lies: x to starboard, the bow at -y.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/arenas/tide.gdshaderinc"
const vec3 SUN = vec3(-.62109, -.45079, .64112);
const vec3 SUNLIGHT = vec3(3.3, 2.611, 1.74), SKY_UP = vec3(.533, .732, .908), SKY_DOWN = vec3(.169, .139, .307);

// Half the ship's width along her.
float ship_half(float y) { return y > 84. ? 38. - 9. * pow((y - 84.) / 112., 1.7) : y > -96. ? 38. : 38. * max(0., 1. - pow(min(1., (-96. - y) / 168.), 2.1)); }

float hash1(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

// The same broad light as on everything painted (shaders/paint), for things that move in a way of their own.
vec3 ship_light(vec3 base, vec3 n, vec3 more) {
	base = pow(max(base, 0.), vec3(.74)) * .84;
	float c = max(dot(n, SUN), 0.);
	c = mix(c, .5 * smoothstep(.03, .13, c) + .22 * smoothstep(.38, .5, c) + .2 * c, .8);
	vec3 o = base / PI * (mix(SKY_DOWN, SKY_UP, .5 * n.z + .5) + SUNLIGHT * c) + more * base;
	float lum = dot(o, vec3(.3, .59, .11));
	o = max(mix(vec3(lum), o, 1.24), 0.);
	o += base * vec3(.08, .136, .24) * (1. - smoothstep(.02, .3, lum));
	vec3 over = max(o - .72, 0.);
	return min(o, vec3(.72)) + over / (1. + over * 3.4);
}
#endif
