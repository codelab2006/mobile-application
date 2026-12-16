shader_type canvas_item;
render_mode unshaded, blend_mul;

#include "res://Shaders/TorchMask.gdshaderinc"

void vertex() {
    vec2 world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
    torch_uv = (world_pos - torch_rect.xy) / torch_rect.zw;
}

void fragment() {
    COLOR.rgb = 1.0 - torch_opacity(COLOR.rgb * torch_weight(torch_uv));
}
