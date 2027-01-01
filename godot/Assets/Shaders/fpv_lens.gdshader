shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, filter_linear;

// 0 = AnalogVtx (5.8 GHz FPV goggles), 1 = DigitalHd, 2 = Clean
uniform int video_mode = 0;
uniform bool fisheye_enabled = true;
uniform float goggle_mask_enabled = 0.0;

uniform float distortion_k : hint_range(0.0, 0.4) = 0.14;
uniform float chromatic_strength : hint_range(0.0, 0.01) = 0.0022;
uniform float vignette_strength : hint_range(0.0, 0.8) = 0.16;
uniform float speed_factor : hint_range(0.0, 1.0) = 0.0;

uniform float static_intensity : hint_range(0.0, 1.0) = 0.08;
uniform float rolling_glitch : hint_range(0.0, 1.0) = 0.0;
uniform float chroma_bleed : hint_range(0.0, 1.0) = 0.04;
uniform float impact_breakout : hint_range(0.0, 1.0) = 0.0;
uniform float scanline_strength : hint_range(0.0, 1.0) = 0.14;

// Raycast-occluded optical sun lens glare (fed by FpvCameraRig)
uniform vec2 sun_screen_uv = vec2(0.5, 0.5);
uniform float sun_glare_strength : hint_range(0.0, 2.0) = 0.0;
uniform vec3 sun_glare_color : source_color = vec3(1.0, 0.78, 0.44);

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float hash11(float p) {
	p = fract(p * 0.1031);
	p *= p + 33.33;
	p *= p + p;
	return fract(p);
}

vec2 apply_barrel(vec2 centered, float k, float zoom) {
	float r2 = dot(centered, centered);
	vec2 distorted = centered * (1.0 + k * r2) * zoom;
	return clamp(distorted * 0.5 + 0.5, vec2(0.0), vec2(1.0));
}

vec3 compute_sun_glare(vec2 scene_uv, vec2 sun_uv, float strength, vec3 tint, vec2 pixel_size) {
	if (strength <= 0.001) {
		return vec3(0.0);
	}
	float aspect = pixel_size.y / max(pixel_size.x, 1e-5);
	vec2 d = scene_uv - sun_uv;
	vec2 da = vec2(d.x * aspect, d.y);
	float dist = length(da);

	// Refined wide-angle FPV optical solar bloom + crisp horizontal anamorphic lens streak
	float core_halo = exp(-dist * 7.5) * 0.26 + exp(-dist * 2.6) * 0.075;
	float anamorphic_streak = exp(-abs(d.y) * 30.0) * exp(-abs(d.x) * 2.4) * 0.22;

	// Subtle secondary internal lens ghost opposite screen center
	vec2 ghost_uv = vec2(1.0) - sun_uv;
	vec2 dg = (scene_uv - ghost_uv) * vec2(aspect, 1.0);
	float ghost_ring = exp(-pow(length(dg) - 0.048, 2.0) * 560.0) * 0.065;
	float ghost_dot = exp(-length(dg * 1.35) * 14.0) * 0.05;

	vec3 streak_tint = mix(tint, vec3(1.0, 0.95, 0.86), 0.40);
	vec3 glare = tint * (core_halo + ghost_ring + ghost_dot) + streak_tint * anamorphic_streak;
	return glare * strength;
}

void fragment() {
	vec2 centered = SCREEN_UV * 2.0 - 1.0;
	float r2 = dot(centered, centered);

	float active_k = fisheye_enabled ? distortion_k : 0.0;
	float active_chroma = (fisheye_enabled && video_mode != 2) ? chromatic_strength : 0.0;
	float max_k = active_k + active_chroma * 2.0;
	float zoom = 1.0 / (1.0 + max_k * 2.0);

	vec3 final_color;

	if (video_mode == 2) {
		// Mode 2: CLEAN — zero analog static, scanlines, chroma bleed, or sync-tear.
		vec2 uv_clean = fisheye_enabled ? apply_barrel(centered, active_k, zoom) : SCREEN_UV;
		final_color = texture(screen_texture, uv_clean).rgb;
	} else if (video_mode == 1) {
		// Mode 1: DIGITAL HD — crisp optical lens barrel + subtle dynamic speed vignette, ZERO analog static/scanlines.
		float chroma = active_chroma * r2;
		vec2 uv_r = fisheye_enabled ? apply_barrel(centered, active_k + chroma, zoom) : SCREEN_UV;
		vec2 uv_g = fisheye_enabled ? apply_barrel(centered, active_k, zoom) : SCREEN_UV;
		vec2 uv_b = fisheye_enabled ? apply_barrel(centered, max(0.0, active_k - chroma), zoom) : SCREEN_UV;

		vec3 hd_col;
		hd_col.r = texture(screen_texture, uv_r).r;
		hd_col.g = texture(screen_texture, uv_g).g;
		hd_col.b = texture(screen_texture, uv_b).b;

		float hd_vig = smoothstep(0.58, 1.68, r2) * (vignette_strength * 0.85 + speed_factor * 0.22);
		vec3 hd_glare = compute_sun_glare(uv_g, sun_screen_uv, sun_glare_strength, sun_glare_color, SCREEN_PIXEL_SIZE);
		final_color = hd_col * (1.0 - clamp(hd_vig, 0.0, 0.58)) + hd_glare;
	} else {
		// Mode 0: ANALOG 5.8 GHz VTX FPV GOGGLES
		float t = TIME;
		float glitch = clamp(rolling_glitch, 0.0, 1.0);
		float breakout = clamp(impact_breakout, 0.0, 1.0);
		float rf_snow = clamp(static_intensity, 0.0, 1.0);
		float ntsc_bleed = clamp(chroma_bleed, 0.0, 1.0);

		// 1. Rolling horizontal sync-tear bars & multipath horizontal phase jitter (skipped when link is strong!)
		float tear_envelope = 0.0;
		float horiz_shift = 0.0;
		if (glitch > 0.015 || breakout > 0.005) {
			float band1_pos = fract(t * 0.42);
			float band2_pos = fract(-t * 0.71 + 0.37);
			float band1 = exp(-pow((SCREEN_UV.y - band1_pos) * 9.5, 2.0));
			float band2 = exp(-pow((SCREEN_UV.y - band2_pos) * 16.0, 2.0));
			tear_envelope = clamp(band1 * 0.85 + band2 * 0.55, 0.0, 1.0);

			float line_id = floor(FRAGCOORD.y * 0.5);
			float line_jitter = (hash11(line_id + floor(t * 59.94) * 13.7) - 0.5) * 2.0;
			float coarse_tear_id = floor(SCREEN_UV.y * 28.0);
			float coarse_jitter = (hash11(coarse_tear_id + floor(t * 24.0) * 7.3) - 0.5) * 2.0;

			horiz_shift += line_jitter * (0.0005 + 0.024 * glitch * glitch) * (0.35 + 0.95 * tear_envelope);
			horiz_shift += coarse_jitter * 0.055 * breakout * step(0.32, hash11(coarse_tear_id + floor(t * 36.0)));
		}

		// 2. Optical lens barrel + NTSC horizontal chroma bleed
		float lens_chroma = active_chroma * r2;
		float ntsc_offset = (0.0009 + 0.0115 * ntsc_bleed) * (1.0 + 0.75 * tear_envelope * glitch);

		vec2 uv_base_g = fisheye_enabled ? apply_barrel(centered, active_k, zoom) : SCREEN_UV;
		vec2 uv_base_r = fisheye_enabled ? apply_barrel(centered, active_k + lens_chroma, zoom) : SCREEN_UV;
		vec2 uv_base_b = fisheye_enabled ? apply_barrel(centered, max(0.0, active_k - lens_chroma), zoom) : SCREEN_UV;

		vec2 uv_g = vec2(fract(uv_base_g.x + horiz_shift), uv_base_g.y);
		vec2 uv_r = vec2(fract(uv_base_r.x + horiz_shift + ntsc_offset), uv_base_r.y);
		vec2 uv_b = vec2(fract(uv_base_b.x + horiz_shift - ntsc_offset * 1.15), uv_base_b.y);

		vec3 color;
		color.r = texture(screen_texture, uv_r).r;
		color.g = texture(screen_texture, uv_g).g;
		color.b = texture(screen_texture, uv_b).b;

		// Subtle horizontal analog chroma smear when RSSI drops
		if (ntsc_bleed > 0.12) {
			vec3 smear = texture(screen_texture, vec2(fract(uv_g.x - ntsc_offset * 1.6), uv_g.y)).rgb;
			color = mix(color, vec3(smear.r, color.g, smear.b), ntsc_bleed * 0.24);
		}

		// 3. Desaturation inside heavy multipath tear bands (analog color-burst loss!)
		float luma = dot(color, vec3(0.299, 0.587, 0.114));
		float color_loss = clamp(glitch * (0.28 + 0.68 * tear_envelope) + breakout * 0.65, 0.0, 0.92);
		color = mix(color, vec3(luma), color_loss);

		// 4. Fine animated RF snow + horizontal white/dark multipath streaks
		float frame_tick = floor(t * 60.0);
		vec2 snow_cell = floor(FRAGCOORD.xy * vec2(0.5, 0.85));
		float fine_grain = hash12(snow_cell + vec2(frame_tick * 17.3, frame_tick * 9.1));

		vec2 streak_cell = floor(FRAGCOORD.xy * vec2(0.06, 0.65));
		float streak_rnd = hash12(streak_cell + vec2(frame_tick * 31.7, frame_tick * 5.9));
		float streak_prob = clamp(rf_snow * 0.42 + glitch * 0.35 * tear_envelope, 0.0, 0.85);
		float white_streak = step(1.0 - streak_prob * 0.36, streak_rnd);
		float dark_streak = step(streak_rnd, streak_prob * 0.22);

		float grain_blend = clamp(rf_snow * 0.20 + rf_snow * rf_snow * 0.52 + tear_envelope * glitch * 0.26, 0.0, 0.85);
		vec3 snow_vec = vec3(fine_grain * 0.92 + 0.04);
		color = mix(color, snow_vec, grain_blend * 0.56);
		color = mix(color, vec3(0.95, 0.97, 1.0), white_streak * clamp(rf_snow * 0.58 + glitch * 0.48, 0.0, 0.82));
		color = mix(color, vec3(0.04, 0.04, 0.05), dark_streak * clamp(rf_snow * 0.48 + glitch * 0.38, 0.0, 0.72));

		// 5. Impact crash breakout flash (sharp white/static horizontal tear burst)
		if (breakout > 0.005) {
			float crash_band = step(0.38, hash11(floor(SCREEN_UV.y * 34.0) + frame_tick * 3.1));
			float crash_noise = hash12(floor(FRAGCOORD.xy * vec2(0.25, 0.9)) + frame_tick * 23.0);
			vec3 flash_col = mix(vec3(crash_noise), vec3(0.96, 0.98, 1.0), 0.45 * crash_band);
			color = mix(color, flash_col, clamp(breakout * (0.45 + 0.55 * crash_band), 0.0, 0.92));
		}

		// 6. Subtle goggle CRT/OLED scanlines + optical speed vignette
		float scan = sin(FRAGCOORD.y * 3.14159265) * 0.5 + 0.5;
		color *= (1.0 - scanline_strength * 0.24 * scan);

		float vp_aspect = SCREEN_PIXEL_SIZE.y / max(SCREEN_PIXEL_SIZE.x, 1e-5);
		float half_w_43 = min(0.5, 0.5 * ((4.0 / 3.0) / max(vp_aspect, 0.1)));
		float half_h_43 = 0.484;

		float active_r2 = r2;
		if (goggle_mask_enabled > 0.5) {
			vec2 goggle_centered = vec2(
				(SCREEN_UV.x - 0.5) / max(half_w_43, 0.01),
				(SCREEN_UV.y - 0.5) / half_h_43);
			active_r2 = dot(goggle_centered, goggle_centered);
		}

		float vignette = smoothstep(0.54, 1.66, active_r2) * (vignette_strength + speed_factor * 0.24 + glitch * 0.14);
		vec3 analog_glare = compute_sun_glare(uv_g, sun_screen_uv, sun_glare_strength * 0.92, sun_glare_color, SCREEN_PIXEL_SIZE);
		final_color = color * (1.0 - clamp(vignette, 0.0, 0.68)) + analog_glare;

		// 7. Authentic 4:3 Analog Goggle CRT Optical Bezel Mask (only in Analog 5.8G when enabled)
		if (goggle_mask_enabled > 0.5) {
			vec2 p_aspect = vec2((SCREEN_UV.x - 0.5) * vp_aspect, SCREEN_UV.y - 0.5);
			vec2 box_half = vec2(half_w_43 * vp_aspect, half_h_43);
			float corner_r = 0.068;
			vec2 q = abs(p_aspect) - (box_half - vec2(corner_r));
			float sdf = length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - corner_r;

			// Soft optical eyepiece inner falloff + crisp rounded CRT aperture
			float viewport_mask = 1.0 - smoothstep(-0.004, 0.008, sdf);
			float inner_shadow = smoothstep(-0.048, -0.002, sdf) * 0.30;
			vec3 inside_col = final_color * (1.0 - inner_shadow);

			// Dark matte goggle optical housing (#040507) with faint molded depth near rim
			vec3 housing_base = vec3(0.0157, 0.0196, 0.0275);
			float housing_sheen = exp(-max(sdf, 0.0) * 16.0) * 0.022;
			vec3 housing_col = housing_base + vec3(0.016, 0.020, 0.028) * housing_sheen;

			// Faint inner glass rim highlight around the 4:3 CRT lens perimeter
			float rim_band = exp(-pow((sdf - 0.0025) / 0.0042, 2.0));
			float top_left_bias = clamp(0.65 - (p_aspect.y * 0.45) - (p_aspect.x * 0.18), 0.35, 1.0);
			vec3 glass_rim = vec3(0.32, 0.38, 0.46) * (rim_band * 0.16 * top_left_bias);

			final_color = mix(housing_col, inside_col, viewport_mask) + glass_rim;
		}
	}

	COLOR = vec4(final_color, 1.0);
}
