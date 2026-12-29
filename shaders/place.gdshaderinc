#ifndef HAS_PLACE
#define HAS_PLACE
// What every shader of an arena shares: its clock, its haze, and its axes (x right, y away from the player, z up; Godot's own are x, z, -y).
global uniform float arena_time;
global uniform vec3 arena_haze;
global uniform vec2 arena_haze_way;
uniform float hazy = 1.;
#ifdef SURFACE
varying vec3 sight;
#endif

vec3 to_arena(vec3 v) { return vec3(v.x, -v.z, v.y); }
vec3 to_godot(vec3 v) { return vec3(v.x, v.z, -v.y); }

vec3 haze(vec3 c, float far) { return mix(c, arena_haze, hazy * smoothstep(arena_haze_way.x, arena_haze_way.y, far)); }
#endif
