// A card: its picture, its back and its edge. Nothing of the arena's light falls on it, so it reads the same everywhere.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

uniform sampler2D front : source_color, filter_linear_mipmap_anisotropic, hint_default_black;
uniform sampler2D back : source_color, filter_linear_mipmap_anisotropic, hint_default_black;
uniform vec4 blank : source_color = vec4(.10, .12, .16, 1.);
uniform float has_front = 0.;
uniform float has_back = 0.;
uniform float dim = 0.;
// 0 paper, 1 sleeve, 2 foil
uniform float finish = 0.;
uniform vec3 edge : source_color = vec3(.80, .77, .70);

varying flat vec2 lies; // in a pile: a shade of its own, 1

void vertex() { lies = INSTANCE_CUSTOM.xy; }

void fragment() {
	vec3 c;
	if (UV2.x < .5) {
		c = mix(blank.rgb, texture(front, UV, -.6).rgb, has_front);
		if (finish > .5) {
			// A soft band of light that wanders as the card or the eye moves.
			vec3 r = reflect(-VIEW, NORMAL);
			float band = r.x * 1.7 + r.y * 2.3 + UV.x * .9 + UV.y * .5;
			float s = pow(max(0., sin(band * 3.1)), 14.);
			c += finish > 1.5 ? s * .16 * (.6 + .4 * cos(vec3(0., 2.1, 4.2) + band * 7.)) : vec3(s * .07);
		}
	}
	else if (UV2.x < 1.5) c = mix(blank.rgb, texture(back, UV, -.6).rgb, has_back);
	else {
		// The rim of one card: pale, darker where it lies on the next, no two quite the same.
		float each = lies.y > .5 ? .74 + .26 * lies.x : .9;
		c = edge * each * mix(1., .62 + .38 * smoothstep(0., .45, UV.y), lies.y);
	}
	ALBEDO = c * (1. - .55 * dim);
}
