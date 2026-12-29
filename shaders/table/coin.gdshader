// A minted coin: metal that mirrors a small studio, with a beaded ring and fine rays struck into its faces.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

uniform vec3 tint : source_color = vec3(.95, .70, .26);
uniform float struck = 1.; // 0: plain metal, as the letters are

varying vec3 at;
varying vec3 out_;

void vertex() { at = VERTEX; out_ = NORMAL; }

// How high the face is struck at a place on it.
float relief(vec2 p) {
	float r = length(p), a = atan(p.y, p.x);
	float bead = 1. - smoothstep(.0, .034, length(vec2(r - .735, (fract(a * 48. / TAU) - .5) * TAU * .735 / 48.)));
	float rays = (.5 + .5 * sin(a * 72.)) * smoothstep(.60, .66, r) * (1. - smoothstep(.67, .70, r));
	return bead * .022 + rays * .010;
}

vec3 studio(vec3 r) {
	float up = r.y * .5 + .5;
	vec3 c = mix(vec3(.17, .16, .17), vec3(.80, .84, .92), smoothstep(.30, .95, up));
	// A large lamp above on the left, a strip on the right, a warm floor.
	c += 1.25 * smoothstep(.72, .90, dot(r, normalize(vec3(-.45, .62, .64))));
	c += .55 * smoothstep(.10, .02, abs(r.x - .52)) * smoothstep(-.5, .1, r.y);
	c += vec3(.17, .13, .09) * smoothstep(.45, .0, up);
	return c;
}

void fragment() {
	vec3 n = normalize(out_);
	if (struck > .5 && abs(n.z) > .9) {
		vec2 e = vec2(.004, 0.);
		float h = relief(at.xy), side = sign(n.z);
		n = normalize(vec3(-(relief(at.xy + e.xy) - h) / e.x, -(relief(at.xy + e.yx) - h) / e.x, side));
		// Turned metal: the light runs round it.
		float a = atan(at.y, at.x);
		n = normalize(n + .10 * vec3(cos(a), sin(a), 0.) * smoothstep(0., .3, length(at.xy)));
	}
	vec3 seen = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(n, 0.)).xyz);
	vec3 light = studio(reflect(-VIEW, seen));
	float rim = pow(1. - clamp(dot(seen, VIEW), 0., 1.), 4.);
	ALBEDO = min(tint * light + vec3(.10) * light * light + rim * .25 * tint, vec3(1.));
}
