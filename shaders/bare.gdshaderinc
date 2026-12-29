// Flat colour that takes no light: windows, embers, drawn lines. COLOR.rgb is the root of the colour, COLOR.a how clear it is.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/moves.gdshaderinc"
#ifdef MAP
uniform sampler2D map : source_color, filter_linear_mipmap_anisotropic;
#endif

void vertex() {
#ifdef MOVES
	mat4 m = move_of(CUSTOM1.x);
	VERTEX = (m * vec4(VERTEX, 1.)).xyz;
#endif
#ifdef BILLBOARD
	// The way round and the size come from the node, the turn from the camera.
	float size = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * size, INV_VIEW_MATRIX[1] * size, INV_VIEW_MATRIX[2] * size, MODEL_MATRIX[3]);
#endif
}

void fragment() {
	vec4 c = vec4(COLOR.rgb * COLOR.rgb, COLOR.a);
#ifdef MAP
	c *= texture(map, UV);
#endif
	float far = -VERTEX.z;
#ifdef ADD
	c.rgb *= ADD * (1. - hazy * smoothstep(arena_haze_way.x, arena_haze_way.y, far));
	ALBEDO = c.rgb;
	ALPHA = c.a;
#else
	ALBEDO = haze(c.rgb, far);
#ifdef CLEAR
	ALPHA = c.a;
#endif
#endif
}
