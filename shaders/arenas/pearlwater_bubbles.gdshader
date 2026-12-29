shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// Bubbles that rise in strings, wobble and grow: a bright rim, a spark, and nearly nothing between. PLANKTON: specks that hang in the water about the eye.
// Bubbles: COLOR way up, sideways, life, phase. INSTANCE_CUSTOM a number of its own.
#include "res://shaders/arenas/pearlwater_sea.gdshaderinc"
uniform float specks = 0.;
uniform float unit = 1.;
varying vec2 on;
varying float k;

// 0 where a thing would be seen in front of the table, whatever the camera does.
float beside(vec3 eye, vec3 c) {
	if (c.z >= eye.z - .01 || c.z < 0.) return 1.;
	vec2 hit = eye.xy + (c.xy - eye.xy) * eye.z / (eye.z - c.z);
	return max(smoothstep(8.2, 8.9, abs(hit.x)), smoothstep(5.4, 6.1, abs(hit.y)));
}

void vertex() {
	on = VERTEX.xy * 2.;
	vec3 at = MODEL_MATRIX[3].xyz;
	float t = arena_time;
	float size;
	if (specks > .5) {
		// A box of water that goes with the eye; what leaves it on one side comes back on the other.
		vec3 eye = to_arena(CAMERA_POSITION_WORLD), box = vec3(34., 34., 20.) * unit, o = INSTANCE_CUSTOM.xyz * box + vec3(.35 * t, .2 * t + .8 * sin(t * .2 + INSTANCE_CUSTOM.x * 40.), .25 * sin(t * .5 + INSTANCE_CUSTOM.y * 50.)) * unit;
		vec3 c = eye + mod(o - eye + box * .5, box) - box * .5;
		k = smoothstep(2., 5., length(c - eye)) * (1. - smoothstep(12., 17., length(c - eye)));
		// None over the table.
		k *= max(smoothstep(8.6, 10.6, abs(c.x)), smoothstep(5.8, 7.8, abs(c.y))) * beside(eye, c);
		size = (.02 + .035 * INSTANCE_CUSTOM.w) * step(.01, k);
		k *= .3 + .4 * INSTANCE_CUSTOM.w;
		at = to_godot(c);
	} else {
		float life = COLOR.b, u = fract(t / life + COLOR.a), own = INSTANCE_CUSTOM.x;
		vec3 c = to_arena((MODEL_MATRIX * vec4(0., 0., 0., 1.)).xyz);
		c.z += COLOR.r * u;
		c.xy += unit * vec2(sin(t * 2.1 + own * 30. + u * 9.), cos(t * 1.7 + own * 50. + u * 7.)) * (.25 + 1.1 * u) * COLOR.g;
		size = length(MODEL_MATRIX[0].xyz) * (.6 + .8 * u) * smoothstep(0., .04, u) * (1. - smoothstep(.93, 1., u));
		on *= vec2(1. + .12 * sin(t * 7. + own * 20.), 1. - .12 * sin(t * 7. + own * 20.));
		k = beside(to_arena(CAMERA_POSITION_WORLD), c);
		size *= step(.01, k);
		at = to_godot(c);
	}
	VERTEX = (VIEW_MATRIX * vec4(at, 1.)).xyz + vec3(VERTEX.xy * size * 2.2, 0.);
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	float r = length(on);
	if (specks > .5) { ALBEDO = vec3(.62, .95, .9); ALPHA = k * (1. - smoothstep(.2, 1., r)); }
	else {
		float rim = smoothstep(.6, .84, r) * (1. - smoothstep(.88, .95, r)), light = 1. - smoothstep(.13, .19, length(on - vec2(-.34, .38))), low = (1. - smoothstep(.07, .12, length(on - vec2(.36, -.36)))) * .7;
		ALBEDO = mix(vec3(.3, .74, .82), vec3(.92, 1., .98), clamp(light + low + rim * (.45 + .55 * smoothstep(-.4, .7, on.y - on.x)), 0., 1.));
		ALPHA = k * clamp(rim * .85 + light + low + .14 * (1. - smoothstep(.88, .95, r)), 0., 1.);
	}
}
