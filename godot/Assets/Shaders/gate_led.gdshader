shader_type spatial;
render_mode unshaded, cull_disabled;

uniform vec4 led_color : source_color = vec4(0.0, 0.898, 1.0, 1.0);
uniform vec4 secondary_color : source_color = vec4(1.0, 0.78, 0.14, 1.0);
uniform float secondary_mix : hint_range(0.0, 1.0) = 0.0;
uniform float emission_strength : hint_range(0.0, 12.0) = 3.2;
uniform float pulse_speed : hint_range(0.0, 16.0) = 5.0;
uniform float pulse_amplitude : hint_range(0.0, 1.0) = 0.35;
uniform float chase_speed : hint_range(0.0, 12.0) = 3.5;

void fragment() {
	float global_pulse = 0.5 + 0.5 * sin(TIME * pulse_speed);
	float chase_wave = 0.5 + 0.5 * sin((UV.x + UV.y) * 9.0 - TIME * chase_speed);
	float brightness_mod = 1.0 + (global_pulse - 0.5) * 2.0 * pulse_amplitude + (chase_wave - 0.5) * 0.25 * pulse_amplitude;

	vec3 base_col = mix(led_color.rgb, secondary_color.rgb, secondary_mix * global_pulse);
	float fresnel = pow(1.0 - clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0), 1.6);
	vec3 final_col = mix(base_col * 1.15, base_col * 0.85, fresnel * 0.45);

	ALBEDO = final_col * max(0.05, emission_strength * brightness_mod);
}
