// Sand, rock and coral under the waves: the net of light over them, ripples in the sand, and the furrows of brain coral.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/arenas/tide.gdshaderinc"
uniform float own_scale = 1.;
uniform float own_lift = 0.;
uniform float net_power = .4;
uniform float sea_level_of_care = 2.;

void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	if (sea_level_of_care < .5) return;
	vec3 p = (at - vec3(0., 0., own_lift)) / own_scale;
	float up = clamp(n.z * 1.3, 0., 1.);
	float power = net_power;
#ifdef SAND
	// Ripples that the swell has combed into the sand, close by only.
	vec4 w = t_noise(p.xy * .11);
	float comb = sin(p.x * .9 + p.y * 2.3 + 7. * w.x + 2. * w.y), near = 1. - smoothstep(.12, .5, fwidth(p.y) * 1.4);
	base *= 1. + near * (.05 * smoothstep(.1, .5, comb) - .07 * smoothstep(-.35, -.75, comb));
	base = mix(base, base * vec3(1.05, .98, .88), smoothstep(.5, .56, w.z));
	power *= SAND;
#endif
#ifdef MAZE
	vec4 z = t_noise(p.xy * 1.7 / max(.8, .16 * MAZE) + p.z * .9);
	base *= mix(.68, 1.06, smoothstep(.03, .08, abs(fract(z.x * 4.) - .5)));
#endif
	base *= 1. + power * up * t_net(p.xy * .16 + p.z * vec2(.07, .05));
}
