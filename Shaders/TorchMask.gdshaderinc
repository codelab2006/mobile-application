uniform sampler2D torch_mask : filter_linear, repeat_disable;
uniform vec4 torch_rect = vec4(0.0, 0.0, 1.0, 1.0);
varying vec2 torch_uv;

float torch_weight(vec2 uv) {
    // 双线性采样平滑墙角，未到达的格子不接收相邻格的漏光。
    ivec2 grid = textureSize(torch_mask, 0);
    ivec2 cell = clamp(ivec2(uv * vec2(grid)), ivec2(0), grid - 1);
    return texelFetch(torch_mask, cell, 0).r > 0.0 ? texture(torch_mask, uv).r : 0.0;
}

// 先减小弱光的叠加权重。解码时用反函数，单灯的原始衰减保持不变。
vec3 torch_opacity(vec3 intensity) {
    return intensity / (2.0 - intensity);
}
