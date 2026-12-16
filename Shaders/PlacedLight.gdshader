shader_type canvas_item;
render_mode unshaded, blend_mul;

#include "res://Shaders/TorchMask.gdshaderinc"

uniform int page;
uniform int page_count = 1;
varying vec2 position_in_atlas;

void vertex() {
    position_in_atlas = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
    // 相邻分区紧贴，裁掉光源越过分区边缘的部分。
    if (int(SCREEN_UV.y * float(page_count)) != page) {
        discard;
    }
    float offset = float(page) / (SCREEN_PIXEL_SIZE.y * float(page_count));
    vec2 world_pos = position_in_atlas - vec2(0.0, offset);
    vec2 mask_uv = (world_pos - torch_rect.xy) / torch_rect.zw;
    COLOR.rgb = 1.0 - torch_opacity(COLOR.rgb * torch_weight(mask_uv));
}
