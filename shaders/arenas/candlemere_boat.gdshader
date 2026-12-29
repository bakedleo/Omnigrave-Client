shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Little boats that carry their lanterns over the lake. INSTANCE_CUSTOM.x: which one. COLOR.a: 1 the lantern.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec4 boats[6];
uniform vec3 lamp = vec3(5., 0., 9.);
varying vec3 at;
varying vec3 on;

void vertex() {
	int i = int(INSTANCE_CUSTOM.x + .5);
	vec4 b = boats[i];
	float t = arena_time + float(i) * 3., roll = .06 * sin(t * 1.1), pitch = .05 * sin(t * .8 + 1.);
	on = VERTEX;
	vec3 p = VERTEX * b.w;
	p.z += pitch * p.x + roll * p.y + .3 * sin(t * .9);
	p.xy = vec2(cos(b.z) * p.x - sin(b.z) * p.y, sin(b.z) * p.x + cos(b.z) * p.y) + b.xy;
	p.z += MODEL_MATRIX[3].x * 0. + INSTANCE_CUSTOM.y;
	at = p;
	VERTEX = (VIEW_MATRIX * MODEL_MATRIX * vec4(p, 1.)).xyz;
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	vec3 n = normalize(cross(dFdx(at), dFdy(at))), g = normalize(cross(dFdx(on), dFdy(on))), c = COLOR.rgb * COLOR.rgb;
	if (!FRONT_FACING) n = n;
	vec3 l = lamp - on;
	float d = length(l), sees = abs(dot(g, l / d)), beat = .85 + .15 * g_noise(vec2(arena_time * 5., 2.));
	vec3 o = c * mix(vec3(.16, .20, .36), vec3(.40, .52, .82), smoothstep(.1, .2, abs(n.z)));
	o += c * vec3(1., .56, .22) * (smoothstep(.12, .2, sees) * 26. / (d * d + 14.)) * beat;
	ALBEDO = haze(mix(o, vec3(1., .80, .42) * beat, COLOR.a), -VERTEX.z);
}
