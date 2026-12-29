#ifndef ASTRAL_FAR
#define ASTRAL_FAR
// Everything outside the ship's windows. A vertex is a way to look, not a place: nothing out there comes nearer when the player leans over.
// It is drawn behind the room, so that a pixel is only painted where a window shows it. `turn` leads from the sky's axes to the arena's.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform mat3 turn;
uniform vec3 sun = vec3(0., 1., 0.);

vec4 far_off(vec3 way, mat4 view, mat4 projection) {
	vec4 p = projection * vec4(mat3(view) * to_godot(turn * way), 1.);
	p.z = p.w * 1e-7;
	return p;
}

vec2 on_ball(vec3 n) { return vec2(atan(n.y, n.x) / TAU, .5 - asin(clamp(n.z, -1., 1.)) / PI); }

// Two steps of daylight with a soft edge.
float daylight(float c) { return .74 * smoothstep(-.03, .05, c) + .26 * smoothstep(.34, .44, c); }

// Bright things roll off instead of burning out.
vec3 seen(vec3 c) { return 1. - exp(-c * 1.25); }
#endif
