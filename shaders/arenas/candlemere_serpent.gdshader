shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Something old lives in the lake. Once in a while its neck and back come up, travel a stretch and go down again.
// UV.x runs from the head (0) to the tail (1), UV.y around it.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec4 way_ = vec4(-150., 560., 210., 80.); // the middle of its round and half its axes
uniform float level = -46.;
uniform float round_ = 71.;
varying vec3 at;
varying float belly;
varying float under;

vec3 spine(float s, float t, float up) {
	float a = t * .045 - s * .62;
	vec3 p = vec3(way_.x + cos(a) * way_.z, way_.y + sin(a) * way_.w, 0.);
	// Humps that stay where they are along it while it slides through them, and a neck held high.
	float hump = sin(s * 21. - t * .5) * 12. * smoothstep(.16, .34, s) * (1. - smoothstep(.7, 1., s)) - 5., neck = 34. * (1. - smoothstep(.02, .24, s)) - 7. * smoothstep(.05, .0, s);
	p.z = level + hump + neck - 52. * (1. - up);
	return p;
}

void vertex() {
	float t = arena_time, beat = fract(t / round_), up = smoothstep(.10, .20, beat) * (1. - smoothstep(.62, .74, beat)), s = UV.x;
	vec3 p = spine(s, t, up), f = normalize(spine(s - .01, t, up) - spine(s + .01, t, up)), r = normalize(cross(f, vec3(0., 0., 1.))), u = cross(r, f);
	float thick = 6.2 * smoothstep(1.02, .45, s) * mix(.52, 1., smoothstep(.05, .32, s)), head = smoothstep(.075, .045, s);
	thick = mix(thick, 4.6 * sqrt(max(0., 1. - pow(s / .045 - .55, 2.) * 1.2)), head);
	float a = UV.y * TAU;
	belly = -sin(a);
	// A row of fins along its back.
	float fin = pow(max(0., sin(a)), 9.) * (.35 + .65 * abs(sin(s * 95.))) * 4.4 * (1. - head) * smoothstep(1., .6, s);
	at = p + (r * cos(a) + u * sin(a)) * thick + u * fin;
	under = step(up, .001);
	VERTEX = under > .5 ? vec3(0.) : (VIEW_MATRIX * MODEL_MATRIX * vec4(at, 1.)).xyz;
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	vec3 n = normalize(cross(dFdx(at), dFdy(at)));
	n *= sign(n.z + .001);
	float s = UV.x * 120., row = floor(s), scale_ = smoothstep(.42, .5, length(vec2(fract(s) - .5, fract(UV.y * 9. + .5 * mod(row, 2.)) - .5)));
	vec3 c = mix(vec3(.045, .16, .20), vec3(.10, .30, .33), scale_ * .6);
	c = mix(c, vec3(.42, .52, .46), smoothstep(.35, .5, belly));
	float light = smoothstep(.45, .55, n.z + .2 * n.x);
	c *= mix(vec3(.55, .65, .95), vec3(1.15, 1.35, 1.7), light);
	// Two small lamps for eyes, water that runs off its sides.
	c = mix(c, vec3(1., .85, .35), step(length(vec2((UV.x - .020) * 160., (abs(UV.y - .25) - .13) * 26.)), .62));
	c += vec3(.5, .65, .8) * smoothstep(5., .0, at.z - level) * step(.5, g_noise(vec2(UV.y * 20., at.z * .4 + arena_time * 3.))) * .5;
	ALBEDO = haze(c, -VERTEX.z);
}
