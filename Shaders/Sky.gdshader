shader_type canvas_item;
render_mode unshaded;

uniform vec4 sky_top;
uniform vec4 horizon;
uniform float horizon_ratio = 0.5;

void fragment() {
    float h = 1.0;
    if (horizon_ratio > 0.0) {
        h = clamp(UV.y / horizon_ratio, 0.0, 1.0);
    }
    COLOR = vec4(mix(sky_top.rgb, horizon.rgb, h * h), 1.0);
}
