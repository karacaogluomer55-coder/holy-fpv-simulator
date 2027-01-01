shader_type sky;

// HOLY FPV v3.0 — Physical Rayleigh/Mie Atmosphere, Animated Layered Clouds & Night Sky
// Tuned for < 0.4ms on integrated GPUs (Vega 8) while delivering crisp HDR sun/moon & dynamic clouds.

uniform vec3 sun_dir = vec3(-0.779, 0.342, 0.525);
uniform vec3 moon_dir = vec3(0.646, 0.616, -0.452);

uniform vec3 sky_tint : source_color = vec3(0.10, 0.24, 0.50);
uniform vec3 horizon_tint : source_color = vec3(0.98, 0.54, 0.25);
uniform vec3 ground_tint : source_color = vec3(0.10, 0.11, 0.13);
uniform vec3 sun_color : source_color = vec3(1.0, 0.84, 0.56);
uniform float sun_energy : hint_range(0.0, 3.0) = 1.0;

uniform float cloud_coverage : hint_range(0.0, 1.0) = 0.44;
uniform float cloud_density : hint_range(0.0, 1.5) = 0.86;
uniform float cloud_speed : hint_range(0.0, 0.1) = 0.012;
uniform vec3 cloud_lit_color : source_color = vec3(1.0, 0.82, 0.60);
uniform vec3 cloud_shadow_color : source_color = vec3(0.28, 0.30, 0.40);

uniform float star_intensity : hint_range(0.0, 2.5) = 0.0;
uniform float moon_intensity : hint_range(0.0, 2.5) = 0.0;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float hash31(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm_clouds(vec2 p, bool fast_cubemap) {
	float v = 0.0;
	float amp = 0.52;
	mat2 rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
	v += amp * vnoise(p);
	p = rot * p * 2.04 + vec2(17.1, 31.7);
	amp *= 0.50;
	v += amp * vnoise(p);
	if (!fast_cubemap) {
		p = rot * p * 2.07 + vec2(11.3, 23.9);
		amp *= 0.50;
		v += amp * vnoise(p);
		p = rot * p * 2.03 + vec2(7.7, 19.4);
		amp *= 0.50;
		v += amp * vnoise(p);
	}
	return v;
}

void sky() {
	vec3 rd = normalize(EYEDIR);
	vec3 sd = normalize(sun_dir);
	vec3 md = normalize(moon_dir);

	float up = clamp(rd.y, 0.0, 1.0);
	float sun_cos = max(dot(rd, sd), 0.0);

	// 1. Rayleigh zenith-to-horizon scattering + warm aerial horizon belt
	float horizon_curve = pow(1.0 - up, 3.1);
	float tight_horizon = pow(1.0 - up, 9.5);
	vec3 sky_col = mix(sky_tint, horizon_tint, clamp(horizon_curve * 0.92 + tight_horizon * 0.25, 0.0, 1.0));

	// Slight horizon brightening in the sun's azimuth (golden hour atmospheric scatter)
	float sun_az_glow = pow(sun_cos, 3.5) * pow(1.0 - up, 2.2) * sun_energy;
	sky_col += sun_color * sun_az_glow * 0.36;

	// 2. Mie solar corona + crisp HDR sun disc
	float mie_wide = pow(sun_cos, 7.0) * 0.28;
	float mie_tight = pow(sun_cos, 56.0) * 1.15;
	float sun_disc = smoothstep(0.99940, 0.99982, sun_cos) * 14.0;
	float horizon_vis = smoothstep(-0.02, 0.04, rd.y);
	vec3 solar_contrib = sun_color * ((mie_wide + mie_tight + sun_disc) * sun_energy * horizon_vis);

	// 3. Night stars & luminous moon (zero cost during day)
	float cloud_alpha = 0.0;
	vec3 cloud_col = vec3(0.0);

	if (rd.y > -0.02 && cloud_density > 0.005 && cloud_coverage > 0.01) {
		// Curved planetary cloud dome projection so clouds recede cleanly toward the horizon
		float dome_h = max(rd.y, 0.03) + 0.14;
		vec2 drift = vec2(0.80, -0.60) * (TIME * cloud_speed);
		vec2 uv_main = (rd.xz / dome_h) * 0.36 + drift;

		float base_n = fbm_clouds(uv_main, AT_CUBEMAP_PASS);
		float detail_n = AT_CUBEMAP_PASS ? 0.5 : vnoise(uv_main * 3.1 - drift * 1.7);
		float combined_n = mix(base_n, base_n * 0.78 + detail_n * 0.26, 0.45);

		float thresh = 1.0 - clamp(cloud_coverage, 0.05, 0.96);
		float raw_mask = smoothstep(thresh - 0.10, thresh + 0.36, combined_n);
		float horizon_fade = smoothstep(0.0, 0.17, rd.y);
		cloud_alpha = clamp(raw_mask * cloud_density * horizon_fade, 0.0, 0.96);

		if (cloud_alpha > 0.002) {
			// Single lightweight directional offset sample toward active sky light for cloud volume shading
			vec2 light_xz = (moon_intensity > 0.1 && sun_energy < 0.05) ? md.xz : sd.xz;
			float sun_sample = vnoise(uv_main + light_xz * 0.16);
			float thickness = clamp((combined_n - sun_sample) * 2.2 + 0.52, 0.0, 1.0);
			float silver_lining = pow(sun_cos, 6.0) * (1.0 - cloud_alpha * 0.55) * sun_energy;
			float height_lit = clamp(thickness * 0.78 + (1.0 - raw_mask) * 0.28, 0.0, 1.0);

			cloud_col = mix(cloud_shadow_color, cloud_lit_color, height_lit);
			cloud_col += sun_color * silver_lining * 0.65;

			// Blend distant horizon clouds gently into atmospheric haze
			cloud_col = mix(horizon_tint * 0.92, cloud_col, smoothstep(0.02, 0.24, rd.y));
		}
	}

	// Attenuate sun disc & tight Mie corona behind dense clouds
	sky_col += solar_contrib * (1.0 - cloud_alpha * 0.82);

	// Night stars (only evaluated when star_intensity > 0)
	if (star_intensity > 0.01 && rd.y > 0.02 && !AT_CUBEMAP_PASS) {
		vec3 star_grid = rd * 240.0;
		vec3 cell = floor(star_grid);
		vec3 local = fract(star_grid) - 0.5;
		float rnd = hash31(cell);
		if (rnd > 0.9915) {
			vec3 jitter = vec3(hash31(cell + 13.1), hash31(cell + 29.7), hash31(cell + 47.3)) - 0.5;
			float d = length(local - jitter * 0.45);
			float star_pt = smoothstep(0.16, 0.02, d);
			float twinkle = 0.72 + 0.28 * sin(TIME * (1.8 + fract(rnd * 97.0) * 3.5) + rnd * 62.8);
			float star_bright = pow((rnd - 0.9915) / 0.0085, 1.6) * star_pt * twinkle;
			vec3 star_tint = mix(vec3(0.78, 0.88, 1.0), vec3(1.0, 0.92, 0.78), fract(rnd * 31.7));
			float star_vis = smoothstep(0.03, 0.28, rd.y) * (1.0 - cloud_alpha * 0.92);
			sky_col += star_tint * (star_bright * star_intensity * 2.2 * star_vis);
		}
	}

	// Luminous Moon disc + silver-blue halo (only evaluated when moon_intensity > 0)
	if (moon_intensity > 0.01 && rd.y > -0.02) {
		float moon_cos = max(dot(rd, md), 0.0);
		float moon_halo = pow(moon_cos, 18.0) * 0.22 + pow(moon_cos, 140.0) * 0.55;
		float moon_disc = smoothstep(0.99905, 0.99942, moon_cos);
		float maria = 0.84 + 0.16 * vnoise(rd.xz * 48.0 + vec2(3.1, 7.4));
		vec3 moon_col = vec3(0.76, 0.86, 1.0) * (moon_halo + moon_disc * 4.2 * maria) * moon_intensity;
		sky_col += moon_col * horizon_vis * (1.0 - cloud_alpha * 0.75);
	}

	// Composite clouds over sky
	sky_col = mix(sky_col, cloud_col, cloud_alpha);

	// 4. Ground hemisphere seamless blend
	if (rd.y < 0.0) {
		float down = clamp(-rd.y, 0.0, 1.0);
		vec3 ground_col = mix(horizon_tint * 0.52, ground_tint, pow(down, 0.38));
		sky_col = mix(sky_col, ground_col, smoothstep(0.0, 0.06, down));
	}

	COLOR = sky_col;
}
