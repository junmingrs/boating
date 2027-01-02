#ifndef ROWING_COMMON_INCLUDED
#define ROWING_COMMON_INCLUDED
// One sky model drives the sky, ambient light, water reflections and fog, so they always agree.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"

// Set globally by RowingScenery. All zero (no fog) in scenes that do not use it.
float4 _RowSun;      // xyz: direction to sun
float4 _RowSunColor; // rgb: radiance
float4 _RowZenith, _RowHorizon, _RowGlow;
float4 _RowFog;      // x: ground density, y: base height, z: 1/falloff height, w: haze density
float4 _RowSkyTurn;  // x: turn (radians), y: brightness, z: 1 when a photographed sky is used
TEXTURE2D(_RowSkyMap); SAMPLER(sampler_RowSkyMap);
float4 _PlanarPass;  // x: drawing the water's mirror picture, y: water height, z: with real shadows
#define ROW_WATER_Y -0.06

// Leaves and the branches that carry them move together.
float3 RowSway(float3 ws, float amount)
{
    float t = _Time.y, gust = 0.6 + 0.4 * sin(t * 0.5 + ws.x * 0.05);
    float2 a = float2(sin(t * 1.3 + ws.x * 0.35 + ws.z * 0.2), cos(t * 1.1 + ws.z * 0.4)) + 0.35 * float2(sin(t * 4.1 + ws.y * 2 + ws.x * 3), cos(t * 3.7 + ws.z * 3));
    ws.xz += a * gust * amount; return ws;
}
float RowHash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float RowNoise(float3 x)
{
    float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(RowHash(i), RowHash(i + float3(1,0,0)), f.x), lerp(RowHash(i + float3(0,1,0)), RowHash(i + float3(1,1,0)), f.x), f.y),
        lerp(lerp(RowHash(i + float3(0,0,1)), RowHash(i + float3(1,0,1)), f.x), lerp(RowHash(i + float3(0,1,1)), RowHash(i + float3(1,1,1)), f.x), f.y), f.z);
}
float RowFbm(float3 p, int octaves)
{
    float a = 0.5, s = 0;
    for (int k = 0; k < octaves; k++) { s += a * RowNoise(p); p = p * 2.03 + 7.1; a *= 0.5; }
    return s;
}

// A real sky, photographed all around. Turned so its sun stands where the game's sun is.
float3 RowPhoto(float3 d, float lod)
{
    float2 uv = float2((atan2(d.x, d.z) + _RowSkyTurn.x) * 0.159154943 + 0.5, asin(clamp(d.y, -1, 1)) * 0.318309886 + 0.5);
    return min(SAMPLE_TEXTURE2D_LOD(_RowSkyMap, sampler_RowSkyMap, uv, lod).rgb * _RowSkyTurn.y, 60);
}
float3 RowPaintedSky(float3 d)
{
    float up = saturate(d.y), s = saturate(dot(d, _RowSun.xyz));
    float3 c = lerp(_RowHorizon.rgb, _RowZenith.rgb, 1.0 - exp(-up * 3.6));
    // Warm scattering hugs the horizon on the sun side only; the other half stays cold.
    c += _RowGlow.rgb * (pow(s, 5.0) * 0.55 * exp(-up * 3.0) + pow(s, 48.0) * 0.7);
    return c;
}
float3 RowSky(float3 d)
{
    float3 c;
    if (_RowSkyTurn.z > 0.5) c = min(RowPhoto(float3(d.x, max(d.y, 0.004), d.z), 3), 5);
    else c = RowPaintedSky(d);
    return c;
}
// What a surface mirrors: sky above, dark water and banks below the horizon.
float3 RowMirror(float3 d) { return RowSky(d) * lerp(0.10, 1.0, smoothstep(-0.25, 0.20, d.y)); }
float RowHullWidth(float z) { return 0.92 * sqrt(saturate(1 - pow(abs(z + 0.25) / 2.18, 2.6))); }
float3 RowAmbient(float3 n)
{
    float3 sky = lerp(_RowHorizon.rgb, _RowZenith.rgb, 0.62);
    float3 ground = _RowHorizon.rgb * float3(0.24, 0.23, 0.17);
    // Full-size crowns shade far more of the bank, so the sky fills in a little more.
    return 1.35 * lerp(ground, sky, n.y * 0.5 + 0.5) + _RowGlow.rgb * 0.05 * saturate(dot(n, _RowSun.xyz) * 0.5 + 0.5);
}

// Returns in-scattered light (rgb) and transmittance (a) from the camera to p.
float4 RowFog(float3 p, float2 pixel, int steps)
{
    if (_RowFog.w <= 0.0 || unity_OrthoParams.w > 0.5) return float4(0, 0, 0, 1);
    float3 o = GetCameraPositionWS(), v = p - o; float full = length(v); float3 d = v / max(full, 1e-3);
    float end = min(full, 150.0), jitter = InterleavedGradientNoise(pixel, 0), T = 1.0; float3 L = 0;
    float mu = saturate(dot(d, _RowSun.xyz));
    float3 sunL = _RowSunColor.rgb * (0.035 + 0.30 * pow(mu, 6.0)), skyL = _RowHorizon.rgb * 0.85;
    float previous = 0; if (end < 8.0) steps = 2; // mist only starts 8 m away
    [loop] for (int k = 0; k < steps; k++)
    {
        float t = end * pow(abs(k + jitter) / steps, 1.6), next = end * pow(abs(k + 1.0) / steps, 1.6), ds = next - previous; previous = next;
        float3 q = o + d * t;
        float mist = _RowFog.x * exp(-max(q.y - _RowFog.y, 0) * _RowFog.z) * smoothstep(8.0, 32.0, t), density = _RowFog.w;
        [branch] if (mist > 2e-5)
        {
            float big = RowNoise(q * float3(0.045, 0.10, 0.045) + float3(_Time.y * 0.05, 0, _Time.y * 0.03));
            float small = RowNoise(q * float3(0.19, 0.36, 0.19) + float3(-_Time.y * 0.10, 0, _Time.y * 0.07));
            density += mist * smoothstep(0.34, 0.78, big * 0.7 + small * 0.3) * 2.2;
        }
        // One plain shadow lookup a step: the soft ones take 16 each and the jitter hides the difference.
        float shadow = 1;
        #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        float4 sc = TransformWorldToShadowCoord(q);
        if (sc.z > 0 && sc.z < 1) shadow = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, sc.xyz);
        #endif
        shadow = lerp(shadow, 1.0, GetMainLightShadowFade(q));
        float a = exp(-density * ds);
        L += T * (1 - a) * (skyL + sunL * shadow); T *= a;
    }
    // Beyond the marched range only thin, even haze remains.
    float far = exp(-_RowFog.w * min(max(full - end, 0), 900));
    L += T * (1 - far) * (skyL + sunL); T *= far;
    return float4(L, T);
}

// The same fog as RowFog, solved in one step for the mirror picture. It starts where the ray leaves the water.
float3 RowMirrorFog(float3 c, float3 p)
{
    if (_PlanarPass.x < 0.5 || _RowFog.w <= 0) return c;
    float3 o = GetCameraPositionWS(), v = p - o; o += v * saturate((_PlanarPass.y - o.y) / max(v.y, 1e-3)); v = p - o;
    float full = length(v), y0 = max(o.y - _RowFog.y, 0) * _RowFog.z, y1 = max(p.y - _RowFog.y, 0) * _RowFog.z, rise = y1 - y0;
    float low = abs(rise) < 1e-3 ? exp(-y0) : (exp(-y0) - exp(-y1)) / rise, T = exp(-(_RowFog.w * min(full, 900) + _RowFog.x * 0.75 * low * min(full, 150)));
    float mu = saturate(dot(v / max(full, 1e-3), _RowSun.xyz));
    return c * T + (1 - T) * (_RowHorizon.rgb * 0.85 + _RowSunColor.rgb * (0.035 + 0.30 * pow(mu, 6.0)) * 0.6);
}

struct RowSurface { float3 albedo; float3 normal; float smoothness; float occlusion; float translucency; };
float3 RowLight(RowSurface s, float3 positionWS, float2 screenUV)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    float shadow = sun.shadowAttenuation;
    // Without a shadow map of its own, the mirror picture guesses how much sun reaches the woods.
    if (_PlanarPass.x > 0.5 && _PlanarPass.z < 0.5) shadow = 0.45 * saturate(0.35 + positionWS.y * 0.12);
    float ao = s.occlusion;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        ao *= GetScreenSpaceAmbientOcclusion(screenUV).indirectAmbientOcclusion;
    #endif
    float3 v = GetWorldSpaceNormalizeViewDir(positionWS), h = SafeNormalize(sun.direction + v);
    float nl = saturate(dot(s.normal, sun.direction)), nv = saturate(dot(s.normal, v));
    float rough = max(1 - s.smoothness, 0.05); rough *= rough;
    float nh = saturate(dot(s.normal, h)), dd = nh * nh * (rough * rough - 1) + 1;
    float spec = 0.04 * rough * rough / (dd * dd * max(0.1, saturate(dot(sun.direction, h)) * saturate(dot(sun.direction, h))) * (rough * 4 + 2));
    float through = s.translucency * (0.35 + 0.65 * pow(saturate(dot(-v, sun.direction)), 3)) * saturate(0.6 - dot(s.normal, sun.direction) * 0.4);
    float3 c = s.albedo * _RowSunColor.rgb * shadow * (nl + through * float3(1.1, 1.15, 0.5));
    c += _RowSunColor.rgb * min(spec, 0.6) * nl * shadow;
    c += s.albedo * RowAmbient(s.normal) * ao;
    float fresnel = 0.04 + 0.96 * pow(1 - nv, 5);
    float gloss = fresnel * s.smoothness * s.smoothness * ao;
    [branch] if (gloss > 0.002) c += RowMirror(reflect(-v, s.normal)) * gloss;
    return max(c, 0);
}
#endif
