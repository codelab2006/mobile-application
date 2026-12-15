shader_type canvas_item;
render_mode unshaded;

uniform sampler2D light_map : filter_linear, repeat_disable;
uniform vec4 map_rect;
uniform float daylight;
varying vec2 light_uv;

void vertex() {
    vec2 world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
    light_uv = (world_pos - map_rect.xy) / map_rect.zw;
}

void fragment() {
    float energy = texture(light_map, light_uv).r * daylight * daylight * 4.0;
    COLOR.rgb *= pow(energy / (1.0 + energy), 1.0 / 2.2);
}
