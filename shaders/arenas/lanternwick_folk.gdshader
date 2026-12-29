shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
// The people of the square and what they carry: two flat tones of dusk, and the warm light of the lamps and the hearth they walk past.
// COLOR is the root of the colour; INSTANCE_CUSTOM.x how much it shines by itself, y skin.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec3 key = vec3(-.41, .37, .83);
uniform vec3 lit = vec3(1.02, .82, .72);
uniform vec3 shade = vec3(.4, .36, .52);
uniform int lamps = 0;
uniform vec3 lamp_at[8];
uniform vec3 lamp_light[8];
uniform float lamp_reach[8];
varying vec3 at;
varying vec3 face;
varying vec3 warm;
varying vec2 kind;

void vertex() {
	kind = INSTANCE_CUSTOM.xy;
	// Shapes are squashed: the way they face goes against it.
	mat3 m = mat3(MODEL_MATRIX);
	vec3 n = normalize(m * (NORMAL / vec3(dot(m[0], m[0]), dot(m[1], m[1]), dot(m[2], m[2]))));
	at = to_arena((MODEL_MATRIX * vec4(VERTEX, 1.)).xyz);
	face = to_arena(n);
	warm = vec3(0.);
	for (int i = 0; i < lamps; i++) {
		vec3 l = lamp_at[i] - at;
		float d = length(l), near = max(0., 1. - d / lamp_reach[i]);
		warm += lamp_light[i] * near * near * smoothstep(-.35, .45, dot(face, l / d));
	}
}

void fragment() {
	vec3 n = normalize(face), v = normalize(to_arena(CAMERA_POSITION_WORLD) - at), base = COLOR.rgb * COLOR.rgb;
	float sun = dot(n, key), e = fwidth(sun) * .7 + .004, k = smoothstep(-e, e, sun - .06);
	vec3 o = mix(base * shade * mix(vec3(1.), vec3(1.3, 1.08, .92), kind.y), base * lit, k) + (base * .9 + .03) * warm;
	float edge = 1. - abs(dot(n, v));
	o += (base * .35 + .05) * smoothstep(.72, .78, edge) * smoothstep(.0, .1, sun);
	ALBEDO = mix(o, base * (.35 + .9 * kind.x), step(.001, kind.x));
}
