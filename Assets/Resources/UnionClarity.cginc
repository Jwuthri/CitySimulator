#ifndef UNION_CLARITY_INCLUDED
#define UNION_CLARITY_INCLUDED

// Range weighting rejects strong color changes, including most atlas borders.
// This also limits sharpening of silhouettes and high-contrast compression blocks.
inline half4 UnionClarityTap(sampler2D image, float2 uv, half3 center, half spatial)
{
    half3 sampleColor = tex2D(image, uv).rgb;
    half3 difference = sampleColor - center;
    half distance2 = dot(difference, difference) * (1.0h / 3.0h);
    half weight = spatial * (1.0h - smoothstep(0.0016h, 0.0225h, distance2));
    return half4(sampleColor * weight, weight);
}

// Built-in CG, shader model 3.0. Input and output are gamma-space albedo.
// Pass the texture's xy texel size and the already sampled center RGB.
inline half3 UnionClarity(sampler2D image, float2 uv, float2 texel, half3 center)
{
    float2 p = abs(texel);
    half4 sum = UnionClarityTap(image, uv + float2(p.x, 0), center, 1.0h);
    sum += UnionClarityTap(image, uv - float2(p.x, 0), center, 1.0h);
    sum += UnionClarityTap(image, uv + float2(0, p.y), center, 1.0h);
    sum += UnionClarityTap(image, uv - float2(0, p.y), center, 1.0h);
    sum += UnionClarityTap(image, uv + p, center, 0.5h);
    sum += UnionClarityTap(image, uv - p, center, 0.5h);
    sum += UnionClarityTap(image, uv + float2(p.x, -p.y), center, 0.5h);
    sum += UnionClarityTap(image, uv + float2(-p.x, p.y), center, 0.5h);

    const half3 luma = half3(0.2126h, 0.7152h, 0.0722h);
    half3 local = (sum.rgb + center) / (sum.a + 1.0h);
    half detail = dot(center - local, luma);
    // Suppress tiny block noise and cap the luminance correction at edges.
    half gate = smoothstep(0.002h, 0.012h, abs(detail));
    half correction = clamp(detail * 0.85h, -0.035h, 0.035h) * gate;
    half3 result = center + correction;
    half gray = dot(result, luma);
    half3 chroma = result - gray;
    half chromaStrength = max(max(abs(chroma.r), abs(chroma.g)), abs(chroma.b));
    half saturation = 1.0h + 0.055h * (1.0h - smoothstep(0.12h, 0.40h, chromaStrength));
    return saturate(gray + chroma * saturation);
}

#endif
