shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;
uniform float distortion_k : hint_range(0.0, 0.4) = 0.14;
uniform float chromatic_strength : hint_range(0.0, 0.01) = 0.0022;
uniform float vignette_strength : hint_range(0.0, 0.8) = 0.16;
uniform float speed_factor : hint_range(0.0, 1.0) = 0.0;

vec2 apply_barrel(vec2 centered, float k) {
	float r2 = dot(centered, centered);
	float zoom = 1.0 / (1.0 + k * 1.15);
	vec2 distorted = centered * (1.0 + k * r2) * zoom;
	return clamp(distorted * 0.5 + 0.5, vec2(0.001), vec2(0.999));
}

void fragment() {
	vec2 centered = SCREEN_UV * 2.0 - 1.0;
	float r2 = dot(centered, centered);

	float chroma = chromatic_strength * r2;
	vec2 uv_r = apply_barrel(centered, distortion_k + chroma);
	vec2 uv_g = apply_barrel(centered, distortion_k);
	vec2 uv_b = apply_barrel(centered, max(0.0, distortion_k - chroma));

	vec3 color;
	color.r = texture(screen_texture, uv_r).r;
	color.g = texture(screen_texture, uv_g).g;
	color.b = texture(screen_texture, uv_b).b;

	float vignette = smoothstep(0.55, 1.65, r2) * (vignette_strength + speed_factor * 0.24);
	color *= (1.0 - clamp(vignette, 0.0, 0.65));

	COLOR = vec4(color, 1.0);
}
