shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;

uniform vec4 holo_color : source_color = vec4(0.0, 0.898, 1.0, 1.0);
uniform vec4 rim_color : source_color = vec4(0.62, 0.98, 1.0, 1.0);
uniform float fresnel_power : hint_range(0.5, 8.0) = 2.1;
uniform float base_alpha : hint_range(0.0, 1.0) = 0.22;
uniform float rim_alpha : hint_range(0.0, 1.0) = 0.88;
uniform float glow_strength : hint_range(0.5, 6.0) = 2.2;
uniform float scanline_density : hint_range(0.0, 200.0) = 54.0;
uniform float scanline_speed : hint_range(0.0, 12.0) = 3.2;

varying vec3 local_pos;

void vertex() {
	local_pos = VERTEX;
}

void fragment() {
	float ndotv = clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0);
	float fresnel = pow(1.0 - ndotv, fresnel_power);

	float scan = 0.86 + 0.14 * sin(local_pos.y * scanline_density - TIME * scanline_speed);
	float pulse = 0.92 + 0.08 * sin(TIME * 4.0);

	vec3 col = mix(holo_color.rgb, rim_color.rgb, fresnel) * glow_strength * scan * pulse;
	float alpha = clamp(mix(base_alpha, rim_alpha, fresnel) * scan, 0.05, 0.95);

	ALBEDO = col;
	ALPHA = alpha;
}
