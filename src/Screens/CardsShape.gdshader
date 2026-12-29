shader_type canvas_item;
// Rounds the corners of a card's picture, both measured in the card's width.
uniform float tall = 1.4;
uniform float radius = 0.04;
void fragment() {
	vec2 box = vec2(1.0, tall) * 0.5;
	vec2 p = abs(UV * vec2(1.0, tall) - box) - box + radius;
	float d = length(max(p, 0.0)) - radius;
	float soft = max(fwidth(UV.x), 0.0005);
	COLOR.a *= 1.0 - smoothstep(-soft, 0.0, d);
}
