shader_type spatial;
render_mode unshaded, shadows_disabled;
// Small lamps that blink, each by its own clock. INSTANCE_CUSTOM: beat, share of the time it is on, phase, how slowly it goes (0: at once).
#include "res://shaders/place.gdshaderinc"
void vertex() {
	float f = fract(arena_time * INSTANCE_CUSTOM.x + INSTANCE_CUSTOM.z), on = INSTANCE_CUSTOM.w > 0. ? .5 + .5 * sin(f * TAU) : step(f, INSTANCE_CUSTOM.y);
	COLOR.rgb *= COLOR.rgb * mix(.2, 1.15, on);
}
void fragment() { ALBEDO = COLOR.rgb; }
