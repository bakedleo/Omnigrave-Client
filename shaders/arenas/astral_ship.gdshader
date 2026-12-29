shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_always, shadows_disabled, fog_disabled;
// Other ships: a long hauler with its boxes, shuttles in a hurry, a ring where people live. They are far, so they stand in the sky (astral_far),
// but have a body of their own. COLOR.a: .2 to .4 lamps that blink, .5 lit windows, 1 fire of the engines.
#include "res://shaders/arenas/astral_far.gdshaderinc"
uniform vec3 place = vec3(0., 6., 0.); // arena axes, measured in the same units as the ship
uniform mat3 axes;
uniform vec3 planet = vec3(0., 0., -1.);
uniform vec3 sun_here = vec3(0., 0., 1.);
uniform float size = 1.;
uniform float there = 1.;
uniform float layer = 0.; // which of them is nearer: each has its own depth, so that two that meet never cut into each other
varying vec3 at;
varying vec3 on;

void vertex() {
	on = VERTEX;
	at = place + axes * VERTEX * size;
	vec4 p = PROJECTION_MATRIX * vec4(mat3(VIEW_MATRIX) * to_godot(at), 1.);
	// Behind everything in the room, before the whole sky, and in order among its own faces.
	p.z = p.w * 1e-5 * (2. + 2.2 * layer + clamp((length(place) - length(at)) / (size * 24.), -1., 1.));
	POSITION = there > .002 ? p : vec4(0., 0., -1., 1.);
}

void fragment() {
	vec3 n = normalize(cross(dFdx(at), dFdy(at)));
	if (dot(n, at) > 0.) n = -n;
	vec3 c = COLOR.rgb * COLOR.rgb, o = c * vec3(.030, .040, .075);
	o += c * vec3(1.2, 1.08, .92) * daylight(dot(n, sun_here));
	o += c * vec3(.10, .22, .38) * smoothstep(-.1, .7, dot(n, planet)) * (.4 + .6 * smoothstep(-.4, .5, dot(planet, sun_here) + .5));
	float a = COLOR.a;
	if (a > .9) o = COLOR.rgb * (1.5 + .3 * g_noise(vec2(arena_time * 14., on.y)));
	else if (a > .45) o = COLOR.rgb * COLOR.rgb * (g_hash(floor(on.xy * .9 + .5) + floor(on.z * 1.5)) < .72 ? 1.4 : .12);
	else if (a > .1) o = COLOR.rgb * 1.6 * step(fract(arena_time * .8 + a * 10. * .37), .16) + c * .1;
	ALBEDO = seen(o);
	ALPHA = there;
}
