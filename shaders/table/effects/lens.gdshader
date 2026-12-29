// Over the whole picture, at its edges only: a blow to the player, the end of a game.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
uniform float birth = 0.;
uniform float life = .6;
uniform float power = 0.;
// 1 victory, 2 defeat; from 10 on: life is lost, in the manner of arena kind - 10
uniform float kind = 0.;
uniform vec4 ink : source_color = vec4(1., .1, .1, 1.);
uniform vec4 second : source_color = vec4(1.);
float vein(vec2 p) { return 1. - abs(2. * clouds(p) - 1.); }
varying vec2 at;

void vertex() { at = VERTEX.xy * 2.; POSITION = vec4(at, 1., 1.); }
void fragment() {
	float u = clamp((now - birth) / life, 0., 1.), r = length(at * vec2(.86, .9)), w = atan(at.y, at.x);
	if (kind > 9.5) {
		vec2 size = VIEWPORT_SIZE.xy, q = at * vec2(size.x / size.y, 1.); float t = now - birth, s = kind - 10.;
		// How deep inside the picture, 0 at its rim; the corners go in a little further.
		vec2 g = (1. - abs(at)) * vec2(size.x / size.y, 1.); float d = min(min(g.x, g.y), length(g) * .62 + .0), on = .60 * power * pow(1. - u, 1.3) * smoothstep(0., .07, u), a = 0., c_ = 0.; vec3 c = ink.rgb;
		float n1 = clouds(q * 1.8 + vec2(0., t * .5)), reach = .20 + .10 * power, soft_ = smoothstep(reach, 0., d + .16 * (n1 - .5));
		if (s < .5) { // moonlight, petals on the wind
			a = soft_ * .55;
			for (int i = 0; i < 2; i++) { vec2 p = q * (3.2 + float(i) * 1.7) + vec2(t * 1.6, -t * .8) + float(i) * 7.3, e = floor(p); p = fract(p) - .5; float o = hash(e + 3.); p = turned(o * 6.28 + t * 2.) * (p - (vec2(hash(e), hash(e + 9.)) - .5) * .4); float f = smoothstep(.02, -.02, length(p * vec2(1., 2.)) - .22 * step(.35, o)); a += f * soft_ * .5; c = mix(c, second.rgb, f * .4); }
		}
		else if (s < 1.5) { // crust with fire in its cracks
			float v = vein(q * 1.7 + 3.), hot = smoothstep(.86, .985, v); a = soft_ * (.28 + hot * .8); c = mix(ink.rgb * .5, mix(ink.rgb, vec3(1., .85, .45), smoothstep(.95, 1., v)) * 1.4, hot); c_ = .9 * (1. - hot * .5);
		}
		else if (s < 2.5) { // lanterns out of focus
			a = soft_ * .45;
			for (int i = 0; i < 2; i++) { vec2 p = q * (2.1 + float(i) * 1.5) + vec2(float(i) * 3.7, -t * .5), e = floor(p); p = fract(p) - .5 - (vec2(hash(e), hash(e + 9.)) - .5) * .35; float o = hash(e + 3.), l = length(p), f = smoothstep(.29, .25, l) * (.55 + .8 * smoothstep(.14, .28, l)) * step(.3, o); a += f * soft_ * .8; c = mix(c, mix(ink.rgb, o > .75 ? vec3(1., .25, .15) : second.rgb, .6), f * .7); }
		}
		else if (s < 3.5) { // water that runs in from the rim
			float edge = d + .10 * (n1 - .5) + .025 * sin(q.x * 5. + t * 5.) + .025 * sin(q.y * 6. - t * 4.), in_ = reach * .62 * sin(3.14159 * min(1., pow(u, .6))), wet = smoothstep(in_ + .01, in_ - .03, edge), foam = smoothstep(.05, .0, abs(edge - in_ + .02)) * (.25 + .5 * n1), light = pow(vein(q * 1.6 + vec2(t * .3, -t * .4)), 9.);
			a = wet * (.40 + light * .7) + foam * .8; c = mix(ink.rgb * mix(.6, 1.1, light), vec3(.95, 1., 1.), foam * .85); c_ = .6; on = .75 * power * (1. - smoothstep(.55, 1., u)) * smoothstep(0., .05, u);
		}
		else if (s < 4.5) { // a chart that burns away
			float edge = d + .24 * (clouds(q * 2.6) - .5), in_ = reach * (.35 + .45 * quick(u * 2.)), fine = clouds(q * 5. - vec2(0., t)), burnt = smoothstep(in_ + .02, in_ - .06, edge), glow = smoothstep(.030, 0., abs(edge - in_)) * smoothstep(.36, .62, fine);
			a = burnt * .8 + glow * .7; c = mix(vec3(.030, .016, .010) + ink.rgb * .5 * smoothstep(.62, .8, fine), mix(ink.rgb, vec3(1., .85, .5), glow * glow) * 1.3, glow); c_ = mix(.9, .35, glow); on = .75 * power * (1. - smoothstep(.55, 1., u)) * smoothstep(0., .05, u);
		}
		else if (s < 5.5) { // lightning round the rim
			float jump = floor(t * 14.), v = vein(q * 1.5 + jump * 3.7), v2 = vein(q * 2.6 - jump * 1.9), arc = smoothstep(.955, 1., v) + .6 * smoothstep(.965, 1., v2); a = soft_ * (.38 + 2.2 * arc); c = mix(ink.rgb, vec3(1.), clamp(arc, 0., .85));
		}
		else if (s < 6.5) { // spell fire, gold in it
			float f = clouds(q * vec2(2.6, 1.7) - vec2(0., t * 2.4)), tongue = smoothstep(reach, 0., d + .42 * (f - .38)); a = tongue * .95; c = mix(ink.rgb, second.rgb * 1.2, smoothstep(.55, .95, tongue + .5 * (f - .5))); c_ = .25;
			vec2 p = q * 6. - vec2(0., t * 1.5), e = floor(p); p = fract(p) - .5; float dot_ = smoothstep(.10, .0, length(p)) * step(.7, hash(e)); a += dot_ * soft_ * 1.4; c = mix(c, vec3(1., .9, .6), dot_);
		}
		else { // ale and its froth
			float edge = d + .09 * (n1 - .5) + .02 * sin(q.x * 6. + t * 5.) + .02 * sin(q.y * 7. - t * 4.), in_ = reach * .66 * sin(3.14159 * min(1., pow(u, .6))), wet = smoothstep(in_ + .01, in_ - .03, edge), froth = smoothstep(in_ - .10, in_ - .03, edge) * wet;
			a = wet * .55; c = ink.rgb * (.55 + .6 * n1);
			for (int i = 0; i < 2; i++) { vec2 p = q * (7. + float(i) * 5.) + vec2(float(i) * 3.7, -t * (1. + float(i))), e = floor(p); p = fract(p) - .5 - (vec2(hash(e), hash(e + 9.)) - .5) * .3; float l = length(p), b = .16 + .16 * hash(e + 5.), ring = smoothstep(.07, .0, abs(l - b)) * wet * step(.55, hash(e + 2.)); a += ring * .22; c = mix(c, vec3(1., .94, .8), ring * .6); }
			a = mix(a, .55, froth * n1 * 1.4); c = mix(c, vec3(1., .95, .84) * (.82 + .3 * n1), froth); c_ = .75; on = .75 * power * (1. - smoothstep(.55, 1., u)) * smoothstep(0., .05, u);
		}
		a = clamp(a * on, 0., 1.4);
		ALBEDO = c * a; ALPHA = clamp(a * c_, 0., .95);
	}
	else {
	float n = mist(vec2(w * 4., now * 1.5)), k, cover = 0.;
	if (kind < .5) { k = smoothstep(.72 - .12 * n, 1.35, r) * pow(1. - u, 1.6) * smoothstep(0., .06, u); cover = .5; }
	else if (kind < 1.5) { k = smoothstep(.6, 1.5, r + pow(mist(vec2(w * 9., now * .4)), 2.) * .3) * stay(u, .15, .4) * .8; }
	else { k = smoothstep(.45, 1.4, r + .15 * n) * stay(u, .3, .6); cover = 1.; }
	k *= power * ink.a;
	ALBEDO = ink.rgb * k * (kind > 1.5 ? .25 : .8); ALPHA = clamp(k * cover, 0., .85);
	}
}
