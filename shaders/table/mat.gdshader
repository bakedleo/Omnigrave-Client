// A picture on the table in place of the cloth, darker than it is so that cards and words stay clear, fading at its edges.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;

uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic;
uniform vec4 crop = vec4(0., 0., 1., 1.);
uniform vec2 size = vec2(15.6, 9.6);
uniform float shown = 0.;
// Which long edges run out softly into the other half.
uniform float half_side = 0.;

void fragment() {
	vec3 c = texture(picture, crop.xy + UV * crop.zw).rgb;
	vec2 p = (UV - .5) * size, q = size / 2. - abs(p);
	float edge = smoothstep(0., .5, min(q.x, half_side == 0. ? q.y : (half_side * p.y < 0. ? q.y * .45 : q.y)));
	float mid = length((UV - .5) * vec2(1.1, 1.));
	ALBEDO = c * mix(.42, .30, smoothstep(.1, .7, mid));
	ALPHA = edge * .92 * shown;
}
