// Pen strokes on the cloth, drawn one after another. UV.x: where along the whole drawing, UV.y: the side of the stroke, -1 or 1,
// UV2.x: half its width, NORMAL: the way across it. A stroke is never thinner than the screen can show; it gets fainter instead.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform;

uniform float now = 1e6;
varying float shown;
varying vec4 tone;
varying float half_wide;
varying vec3 from_words;

void vertex() {
	// custom: when it began; words it keeps off: their middle and half their width
	shown = clamp((now - INSTANCE_CUSTOM.x) / .55, 0., 1.);
	from_words = vec3((MODEL_MATRIX * vec4(VERTEX, 1.)).xz * vec2(1., -1.) - INSTANCE_CUSTOM.yz, INSTANCE_CUSTOM.w);
	tone = COLOR;
	vec3 at = (MODELVIEW_MATRIX * vec4(VERTEX, 1.)).xyz;
	vec3 way = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.)).xyz);
	float dot_ = -at.z * 2. / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
	float wide = UV2.x / dot_, least = .62;
	tone.a *= clamp(wide / least, .55, 1.);
	half_wide = max(wide, least) + .5;
	VERTEX = at + way * UV.y * half_wide * dot_;
}

void fragment() {
	if (UV.x > shown) discard;
	float off = from_words.z <= 0. ? 1. : max(abs(from_words.x) - from_words.z - .02, abs(from_words.y) - .085);
	ALBEDO = tone.rgb;
	// One dot of soft edge on both sides.
	ALPHA = tone.a * clamp((1. - abs(UV.y)) * half_wide, 0., 1.) * smoothstep(0., .035, off);
}
