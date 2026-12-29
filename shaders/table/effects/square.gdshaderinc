// One square for each sign: below 20 it lies on the cloth, below 30 it stands and turns to the eye, above that it faces the eye.
#include "common.gdshaderinc"

varying flat vec4 ink;
varying flat vec4 more; // kind, age 0 to 1, chance or a number of its own, seconds
varying flat vec2 reach; // half its width and height in table units
varying vec2 at;
varying vec2 lies; // the place on the table

void vertex() {
	float t = now - INSTANCE_CUSTOM.x, u = t / INSTANCE_CUSTOM.y, kind = INSTANCE_CUSTOM.z;
	at = VERTEX.xy * 2.;
	reach = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz)) * .5;
	ink = COLOR; more = vec4(kind, u, INSTANCE_CUSTOM.w, t);
	vec3 p;
	if (u < 0. || u >= 1.) { VERTEX = vec3(0.); lies = vec2(0.); }
	else {
		if (kind < 19.5) p = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
		else if (kind < 29.5) {
			// Stands upright and turns to the eye.
			vec3 foot = MODEL_MATRIX[3].xyz, away = INV_VIEW_MATRIX[3].xyz - foot;
			vec3 side = normalize(vec3(away.z, 0., -away.x) + vec3(1e-5));
			p = foot + side * at.x * reach.x + vec3(0., (at.y * .5 + .5) * reach.y * 2., 0.);
		}
		else p = MODEL_MATRIX[3].xyz + INV_VIEW_MATRIX[0].xyz * at.x * reach.x + INV_VIEW_MATRIX[1].xyz * at.y * reach.y;
		lies = vec2(p.x, -p.z);
		VERTEX = (VIEW_MATRIX * vec4(p, 1.)).xyz;
		if (kind > 29.5) VERTEX = nearer(VERTEX, max(reach.x, reach.y) * .8);
	}
}

float box(vec2 p, vec2 h, float r) { vec2 q = abs(p) - h + r; return length(max(q, 0.)) + min(max(q.x, q.y), 0.) - r; }
float seg(vec2 p, vec2 a, vec2 b) { vec2 d = b - a, q = p - a; return length(q - d * clamp(dot(q, d) / dot(d, d), 0., 1.)); }
float line(float d, float w) { float f = fwidth(d); return smoothstep(w + f, max(0., w - f * .5), abs(d)); }
