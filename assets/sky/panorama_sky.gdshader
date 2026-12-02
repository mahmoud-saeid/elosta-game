shader_type sky;

uniform sampler2D panorama : source_color, filter_linear_mipmap, repeat_enable;
uniform vec3 horizon_col : source_color = vec3(0.86, 0.79, 0.67);
uniform float horizon_soft : hint_range(0.01, 0.5) = 0.10;

void sky() {
	vec3 d = normalize(EYEDIR);
	vec2 uv = vec2(atan(d.x, d.z) / (2.0 * 3.14159265) + 0.5, acos(clamp(d.y, -1.0, 1.0)) / 3.14159265);
	vec3 c = texture(panorama, uv).rgb;
	float k = smoothstep(-horizon_soft, horizon_soft * 1.6, d.y);
	COLOR = mix(horizon_col, c, k);
}
