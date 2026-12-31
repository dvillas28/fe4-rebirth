shader_type canvas_item;

// The stripes go on from one tile to the next, so they depend on the place in the map and not in what is drawn.
// Distances are in pixels of the map.
const float STRIPE_DISTANCE = 8.0;
const float STRIPE_WIDTH = 2.2;
// How many times as opaque as the rest of the inside. Both fade together.
const float STRIPE_STRENGTH = 3.4;

// 1 or -1: which way they lean.
uniform float direction = 1.0;

varying vec2 place;

void vertex() {
	place = VERTEX;
}

void fragment() {
	// The edge is lighter than the inside. How opaque they are does not tell, because it changes while the zone comes and goes.
	if (COLOR.g < 0.4) {
		float across = place.x + direction * place.y;
		float distance_to_stripe = abs(fract(across / STRIPE_DISTANCE) - 0.5) * STRIPE_DISTANCE;
		float blur = fwidth(across) * 0.5;
		float stripe = 1.0 - smoothstep(STRIPE_WIDTH * 0.5 - blur, STRIPE_WIDTH * 0.5 + blur, distance_to_stripe);
		COLOR.a *= mix(1.0, STRIPE_STRENGTH, stripe);
	}
}
