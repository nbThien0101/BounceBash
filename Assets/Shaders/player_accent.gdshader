shader_type canvas_item;

// P1-P4 Costume Accent Recolor Shader (GDD v1.0.1 Section 1.5.4 & TV1 AS-01):
// Recolors bright red scarf / accent pixels on the 32x32 explorer sprites to match
// P1 (Red), P2 (Blue), P3 (Green), P4 (Yellow) without modifying source PNG assets.
uniform vec4 accent_color : source_color = vec4(0.90, 0.22, 0.27, 1.0);
uniform float recolor_strength : hint_range(0.0, 1.0) = 0.85;

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    // Identify saturated crimson/red scarf pixels (high R, lower G & B, not skin tone)
    float redness = tex.r - max(tex.g, tex.b);
    bool is_scarf_accent = tex.a > 0.5 && tex.r > 0.45 && redness > 0.22 && tex.g < 0.42;

    if (is_scarf_accent) {
        float lum = clamp(dot(tex.rgb, vec3(0.30, 0.59, 0.11)) * 1.45, 0.35, 1.15);
        vec3 target = clamp(accent_color.rgb * lum, 0.0, 1.0);
        COLOR = vec4(mix(tex.rgb, target, recolor_strength), tex.a) * COLOR;
    } else {
        COLOR = tex * COLOR;
    }
}
