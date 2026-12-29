shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Paper birds in the hall, owls round the towers: folded from flat faces, beaten by the wing's distance from the middle. INSTANCE_CUSTOM.x: which one.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/arenas/candlemere_flight.gdshaderinc"
uniform vec3 lit_ : source_color = vec3(1., .93, .78);
uniform vec3 dim_ : source_color = vec3(.62, .48, .52);
uniform float beat = 5.;
varying vec3 at;

void vertex() {
	float n = INSTANCE_CUSTOM.x, t = arena_time;
	vec3 here = flight(n, t), on = flight(n, t + .15) - here, x = normalize(on), y = normalize(cross(vec3(0., 0., 1.), x)), bend = normalize(flight(n, t + .6) - flight(n, t + .3)) - x;
	// It leans into its curve; between beats it glides.
	float glide = smoothstep(-.2, .5, sin(t * .7 + n * 3.)), w = sin(t * beat + n * 2.) * glide * .75 + .16, out_ = abs(VERTEX.y);
	vec3 p = VERTEX * wing_;
	p.z += sin(w) * out_ * wing_ - .25 * out_ * out_ * wing_ * w;
	p.y *= cos(w * .8);
	float lean = clamp(dot(bend, y) * 5., -.7, .7);
	vec3 z = cross(x, y), y2 = y * cos(lean) - z * sin(lean) * -1., z2 = cross(x, normalize(y2));
	p = here + x * p.x + normalize(y2) * p.y + z2 * p.z;
	at = to_arena((MODEL_MATRIX * vec4(p, 1.)).xyz - MODEL_MATRIX[3].xyz) + to_arena(MODEL_MATRIX[3].xyz);
	VERTEX = (VIEW_MATRIX * MODEL_MATRIX * vec4(p, 1.)).xyz;
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	vec3 n = normalize(cross(dFdx(at), dFdy(at))), v = normalize(to_arena(CAMERA_POSITION_WORLD) - at);
	if (dot(n, v) < 0.) n = -n;
	vec3 c = COLOR.rgb * COLOR.rgb;
	ALBEDO = haze(c * mix(dim_, lit_, smoothstep(-.05, .1, dot(n, normalize(vec3(-.3, .4, .8))))) + c * COLOR.a * .8, -VERTEX.z);
}
