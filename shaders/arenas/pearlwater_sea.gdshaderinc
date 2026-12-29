#ifndef HAS_PEARLSEA
#define HAS_PEARLSEA
// The water of Pearlwater: what it does to everything that swims in it.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/arenas/tide.gdshaderinc"
uniform vec3 sea_haze = vec3(.024, .275, .423);
uniform vec2 sea_way = vec2(40., 330.);
const vec3 SUN = vec3(-.279, .339, .898);

// Two tones of light under water, the net of light on the back, then the blue of the distance.
vec3 sunk(vec3 c, vec3 n, vec3 at, float far, float net) {
	float l = dot(n, SUN);
	c *= mix(vec3(.42, .6, .72), vec3(1.05, 1.08, 1.), .5 * smoothstep(-.12, 0., l) + .5 * smoothstep(.45, .55, l));
	c *= 1. + net * max(0., n.z) * .7;
	return mix(c, sea_haze, smoothstep(sea_way.x, sea_way.y, far));
}
#endif
