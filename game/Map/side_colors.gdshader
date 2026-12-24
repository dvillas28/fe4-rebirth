shader_type canvas_item;

// Changes each of the player's colors for the one of another side.

uniform int color_count = 0;
uniform vec3 player_colors[16];
uniform vec3 side_colors[16];

void fragment() {
	for (int i = 0; i < color_count; i++) {
		// Colors are whole steps of 1/255, so this only allows for rounding.
		if (all(lessThan(abs(COLOR.rgb - player_colors[i]), vec3(0.002)))) {
			COLOR.rgb = side_colors[i];
			break;
		}
	}
}
