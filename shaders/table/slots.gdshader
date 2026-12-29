// The places on the felt: a fine double line with cut corners. An open one lights up.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec4 soft : source_color;
uniform vec4 ink : source_color;
uniform vec4 lit : source_color;
varying vec4 kind;

void vertex() { kind = INSTANCE_CUSTOM; }

float cut_box(vec2 p, vec2 h, float c) {
	vec2 q = abs(p) - h;
	return max(max(q.x, q.y), (q.x + q.y + c) * .7071);
}

void fragment() {
	// kind: width, height, open (0 to 1, 2 under the pointer), what (0 plain, 1 marked, 2 a row's outline)
	vec2 p = (UV - .5) * (kind.xy + .3);
	vec2 h = kind.xy / 2. + .04;
	bool row = kind.w > 1.5;
	float outer = cut_box(p, h, row ? .16 : .11);
	float inner = cut_box(p, h - (row ? .07 : .055), row ? .12 : .16);
	float w = fwidth(outer) * .75;
	float a = smoothstep(.011 + w, .011 - w * .2, abs(outer));
	a = max(a, .45 * smoothstep(.005 + w, .005, abs(inner)));
	bool marked = kind.w > .5 && !row;
	// A small mark in each corner of a special place.
	if (marked) a = max(a, .9 * smoothstep(.03 + w, .03, abs(abs(p.x) - h.x + .10) + abs(abs(p.y) - h.y + .10)));
	vec4 c = marked ? vec4(ink.rgb, ink.a * .72) : soft;
	float open = kind.z, on = min(open, 1.);
	float beat = .78 + .22 * sin(TIME * 3.4);
	c = mix(c, vec4(lit.rgb, 1.), on * (open > 1.5 ? 1. : beat));
	float fill = outer < 0. ? on * (open > 1.5 ? .30 : .11 * beat) : on * .35 * pow(max(0., 1. - outer / .13), 2.);
	ALBEDO = c.rgb;
	ALPHA = clamp(max(a * c.a, fill), 0., 1.);
}
