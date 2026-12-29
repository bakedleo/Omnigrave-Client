shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled;
// Candle flames: a pointed drop in three tones that leans and breathes, blue at its foot, in a soft round glow.
// Each instance: the wick is the origin; INSTANCE_CUSTOM is the flame's height, its own time and the strength of the glow.
#include "res://shaders/place.gdshaderinc"
varying vec2 on;
varying float own;
varying float glow;
varying float up;
const float ROOM = 7.;

void vertex() {
	float h = INSTANCE_CUSTOM.x;
	own = INSTANCE_CUSTOM.y * 37.;
	glow = INSTANCE_CUSTOM.z;
	vec3 wick = MODEL_MATRIX[3].xyz, c = (VIEW_MATRIX * vec4(wick, 1.)).xyz, tip = (VIEW_MATRIX * vec4(wick + vec3(0., h, 0.), 1.)).xyz;
	// Upright on the screen, and never quite flat when seen from above.
	vec2 way = tip.xy - c.xy;
	way = normalize(way + vec2(0., .25) * h);
	float tall = max(length(tip.xy - c.xy), h * .72);
	on = VERTEX.xy * ROOM;
	vec2 q = vec2(on.x, on.y) * h;
	c.xy += vec2(way.y, -way.x) * q.x + way * (q.y * tall / h + .45 * tall);
	c.z += h * .35;
	VERTEX = c;
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	float t = arena_time * 1.5 + own;
	// y runs from 0 at the wick to 1 at the tip.
	vec2 p = vec2(on.x, on.y + .45);
	float breath = 1. + .07 * sin(t * 3.7) + .05 * sin(t * 8.3);
	float y = p.y / breath, bend = clamp(y, 0., 1.2);
	p.x += (.06 * sin(t * 1.9) + .035 * sin(t * 5.3 + y * 3.)) * bend * bend;
	float wide = .235 * pow(max(y, 0.), .5) * pow(max(1. - y, 0.), .8) * 2., d = abs(p.x) / max(wide, .001), e = fwidth(p.x) / max(wide, .02);
	float body = (1. - smoothstep(1. - e, 1. + e, d)) * step(0., y) * step(y, 1.);
	vec3 c = mix(vec3(1., .33, .04), vec3(1., .66, .16), smoothstep(.95, .75, d + y * .15));
	c = mix(c, vec3(1., .93, .66), smoothstep(.68, .5, d + abs(y - .36) * .7));
	c = mix(vec3(.1, .2, .85), c, smoothstep(.02, .16, y));
	float r = length(vec2(on.x, on.y + .02)) * 2. / ROOM, halo = max(0., 1. - r);
	halo = (halo * halo * .3 + pow(halo, 7.) * .55) * glow * (.93 + .07 * sin(t * 2.3) + .03 * sin(t * 6.1));
	ALBEDO = c * body * 1.08 + vec3(1., .42, .1) * halo * (1. - body);
	ALPHA = body;
}
