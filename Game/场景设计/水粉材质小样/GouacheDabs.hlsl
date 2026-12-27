// 石材底色用的灰阶水粉笔触。只修改 Albedo，不包含庭院配色、砖缝处理和光照。
// 适用线性颜色空间，默认 1 Unity 单位 = 1 米。GouacheDabs.png 关闭 sRGB，
// 设为 Mirror，开启 Mip Maps。遮罩有意使用红通道，不能直接当彩色贴图乘上去。
//
// 接入当前河湾村材质时，把本文件和 PNG 拷到 Assets 下的专用目录。
// 在使用 PrintLitInput.hlsl 的两套 Shader 的 Properties 中增加
//   [NoScaleOffset] _StoneDabs ("Stone dabs", 2D) = "gray" {}
//   _DabAmount ("Dab amount", Range(0,1)) = 0
//   _DabMeters ("Dab tile width (m)", Range(0.8,6)) = 2.6
// 在共用 UnityPerMaterial 内加 float _DabAmount, _DabMeters;
// 在其外部、ApplyModelPaint 函数前 #include 本文件，并声明
//   TEXTURE2D(_StoneDabs); SAMPLER(sampler_StoneDabs);
// 在 ApplyModelPaint 的 _Plot 有效分支内，调用 CourtyardPaint 后添加
//   paint = HewanGouache(paint, world, TEXTURE2D_ARGS(_StoneDabs, sampler_StoneDabs), _DabMeters, _DabAmount);
// 给 CourtyardStone 绑定 PNG，强度先试 0.55。保留既有顶点色、青苔遮罩和光照。
// 这是片元阶段函数。静态铺地使用世界坐标，移动模型应传米制物体坐标或改用 UV。
#ifndef HEWAN_GOUACHE_DABS_INCLUDED
#define HEWAN_GOUACHE_DABS_INCLUDED

// 对应 URP Core.hlsl 的纹理宏，便于适配各图形后端。
float3 HewanGouache(float3 albedoLinear, float3 world,
                    TEXTURE2D_PARAM(mask, maskSampler), float tileMeters, float amount)
{
    // 与 CourtyardPaint 相同的斜投影。台阶立面也随高度推进采样位置。
    float2 p = (world.xz + world.y * float2(0.46, 0.87)) / max(tileMeters, 0.1);
    float2 q = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.17;
    float coarse = SAMPLE_TEXTURE2D(mask, maskSampler, p).r;
    float fine = SAMPLE_TEXTURE2D(mask, maskSampler, q + float2(0.37, 0.71)).r;
    // 此样张中灰约为 0.518。两层混合减轻镜像平铺的规律感。
    float dab = clamp((lerp(coarse, fine, 0.24) - 0.518) * 10.0, -1.0, 1.0);
    float3 pigment = float3(0.22, 0.157, 0.075) * dab;
    return albedoLinear * (1.0 + saturate(amount) * pigment);
}
#endif
