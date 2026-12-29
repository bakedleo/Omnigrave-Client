shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// A candle: wax that its own flame shines through, a wick, and a flame that breathes, leans and sometimes ducks. The origin is the wick's foot.
// COLOR.r: 0 wax, .5 wick, 1 flame. INSTANCE_CUSTOM: radius, height, seed, whether it floats.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/arenas/candlemere_flicker.gdshaderinc"
varying vec3 on;
varying vec3 at;
varying flat vec4 look;
varying float part;
varying float light;

void vertex() {
	look = INSTANCE_CUSTOM;
	on = VERTEX;
	part = COLOR.r;
	vec3 home = to_arena(MODEL_MATRIX[3].xyz) + hover(look);
	light = flicker(look.z);
	vec3 p = on * vec3(look.xx, part < .25 ? look.y : look.x);
	if (part > .75) {
		float u = on.z / 2.5;
		p.z *= .72 + .36 * light;
		p.xy *= .92 + .16 * light;
		p.xy += draught(look.z) * u * u * look.x * 1.5;
	}
	at = home + p;
	VERTEX = to_godot(at);
	MODELVIEW_MATRIX = VIEW_MATRIX;
	NORMAL = to_godot(vec3(NORMAL.x, -NORMAL.z, NORMAL.y));
	MODELVIEW_NORMAL_MATRIX = mat3(VIEW_MATRIX);
}

void fragment() {
	vec3 v = normalize(to_arena(CAMERA_POSITION_WORLD) - at), n = normalize(to_arena((INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz));
	vec3 c;
	if (part < .25) {
		float k = smoothstep(-.02, .06, dot(n, normalize(vec3(.5, -.6, .55)))), down = -on.z * look.y / look.x;
		c = mix(vec3(.44, .33, .31), vec3(.83, .71, .52), k);
		// The flame lights the wax from within, less and less further down.
		c += vec3(1., .46, .10) * exp(-down * .62) * (.42 + .34 * light) + vec3(.7, .42, .16) * smoothstep(-.12, .0, on.z) * .3;
	} else if (part < .75) c = vec3(.05, .025, .015);
	else {
		float u = clamp(on.z / 2.5, 0., 1.), f = abs(dot(n, v));
		c = mix(vec3(1., .33, .04), vec3(1., .66, .16), smoothstep(.22, .30, f));
		c = mix(c, vec3(1., .93, .66), smoothstep(.55, .63, f + .18 - u * .35) );
		c = mix(vec3(.22, .36, .95), c, smoothstep(.02, .20, u + f * .06));
	}
	ALBEDO = haze(c, -VERTEX.z);
}
