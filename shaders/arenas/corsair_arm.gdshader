shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// An arm of the kraken: a skin about a spine that Corsair.cs bends every frame. UV.x is how far along it, UV.y the angle round it (0 is the pale inside).
// Suckers have their shape in VERTEX and UV2.x = 1.
#include "res://shaders/arenas/corsair_ship.gdshaderinc"
// Each point of the spine, and how far the arm has turned there.
uniform vec4 spine[28];
uniform vec2 ahead = vec2(1., 0.);
uniform float wide = 6.;
varying vec3 n;
varying vec3 way;
varying vec3 own;

void vertex() {
	float l = clamp(UV.x, 0., 1.) * 27., k = fract(l);
	int i = min(int(l), 26);
	if (l >= 27.) k = 1.;
	vec4 p = mix(spine[i], spine[i + 1], k);
	float s = sin(p.w), c = cos(p.w), r = max(.2, wide * pow(1. - UV.x, .86) * (1. + .035 * sin(UV.x * 90.)));
	vec3 in_ = vec3(c * ahead, -s), up = vec3(s * ahead, c), side = vec3(-ahead.y, ahead.x, 0.), out_ = in_ * cos(UV.y) + side * sin(UV.y);
	own = vec3(UV.x, UV.y, UV2.x);
	if (UV2.x > .5) {
		vec3 across = cross(out_, up);
		VERTEX = p.xyz + out_ * r * .88 + (up * VERTEX.x + across * VERTEX.y + out_ * VERTEX.z) * r * .36;
		n = up * NORMAL.x + across * NORMAL.y + out_ * NORMAL.z;
	} else {
		VERTEX = p.xyz + (in_ * cos(UV.y) * (cos(UV.y) > 0. ? .86 : 1.) + side * sin(UV.y)) * r;
		n = out_;
	}
	way = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz - VERTEX;
}

void fragment() {
	vec3 w = normalize(n), v = normalize(way), c = vec3(.332, .0284, .0595);
	if (own.z > .5) c = vec3(.745, .376, .305);
	else {
		float a = abs(own.y);
		vec4 e = t_noise(vec2(own.x * 30., own.y * 2.2)), f = t_noise(vec2(own.x * 85., own.y * 5. + 4.));
		if (e.x > .56) c = vec3(.195, .013, .0395);
		if (f.x > .66 && a > 1.3) c = vec3(.694, .162, .114);
		if (a < .92 + .22 * (e.y - .5) + .1 * (f.y - .5)) c = vec3(.855, .402, .279);
	}
	float s = dot(w, SUN), k = smoothstep(-.012, .012, s - .04);
	vec3 o = c * mix(vec3(.5, .5, .6), vec3(1.02, .96, .86), k);
	// Wet all over: a hard bright mark, and a thin rim.
	float h = dot(w, normalize(SUN + v));
	o += (c * .5 + .16) * k * smoothstep(.95, .96, h + .02 * sin(own.x * 200.));
	o += (c * .35 + .07) * smoothstep(.72, .78, 1. - abs(dot(w, v))) * smoothstep(-.2, .1, s);
	ALBEDO = o;
}
