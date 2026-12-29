Shader "Rowing/Realistic Foliage"
{
    Properties
    {
        _BaseMap ("Colour (RGB) Cutout (A)", 2D) = "white" {}
        _BumpMap ("Leaf shape (plain colour, not packed)", 2D) = "bump" {}
        _Relief ("Leaf shape strength", Range(0, 1)) = 0
        _Root ("Shade between the roots", Range(0, 1)) = 0
        [Toggle] _Picture ("Picture of a whole tree", Float) = 0
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Cutout", Range(0, 1)) = 0.4
        _Wind ("Wind sway (metres)", Range(0, 0.5)) = 0.1
        _Translucency ("Light through leaves", Range(0, 2)) = 0.8
        [Toggle] _Floating ("Hidden inside the boat", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "RowingCommon.hlsl"
        #include "Assets/RealisticWater/Shaders/GerstnerWaves.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Cutoff, _Wind, _Translucency, _Floating, _Relief, _Picture, _Root;
        CBUFFER_END
        float4x4 _RowBoat; // world to boat, set by the rower
        void ClipHull(float3 ws)
        {
            float3 b = mul(_RowBoat, float4(ws, 1)).xyz;
            if (_Floating > 0.5 && _RowBoat._m33 > 0.5) clip(abs(b.x) - RowHullWidth(b.z) - 0.02);
        }
        // Vertex colour: r = occlusion, g = how far this point sways, b = per-plant tone.
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; };
        struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 c : COLOR; };
        V Vert(A i)
        {
            V o; o.ws = RowSway(TransformObjectToWorld(i.p.xyz), i.c.g * _Wind);
            // Lily pads ride the waves; anything standing higher stays put.
            if (_Floating > 0.5) o.ws.y += GerstnerAt(o.ws.xz).offset.y * saturate(1.5 - abs(o.ws.y - ROW_WATER_Y) * 6);
            o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.c = i.c; return o;
        }
        // Each picture of a far tree fades out as it turns edge-on; the one crossing it is then full face.
        float Facing(float3 ws, float3 n) { float2 v = normalize(GetCameraPositionWS().xz - ws.xz); return _Picture > 0.5 ? smoothstep(0.25, 0.60, abs(dot(v, normalize(n.xz + 1e-5)))) : 1; }
        // The direction of each needle and leaf inside the card.
        float3 Shape(float3 n, float3 ws, float2 uv, bool front)
        {
            // Both crossed pictures light as one round tree seen from here, so no seam runs down the middle.
            if (_Picture > 0.5) { float3 away = GetCameraPositionWS() - ws; n = normalize(float3(away.x, 0.15 * length(away.xz), away.z)); }
            float3 b = SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uv).xyz * 2 - 1;
            float3 dx = ddx(ws), dy = ddy(ws); float2 ux = ddx(uv), uy = ddy(uv);
            float3 r1 = cross(dy, n), r2 = cross(n, dx), t = r1 * ux.x + r2 * uy.x, v = r1 * ux.y + r2 * uy.y;
            float size = sign(dot(dx, r1)) * rsqrt(max(max(dot(t, t), dot(v, v)), 1e-20));
            return normalize(n * max(b.z, 0.3) + (t * b.x + v * b.y) * size * _Relief);
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                LODFadeCrossFade(i.cs); ClipHull(i.ws); float4 m = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float a = saturate((m.a - _Cutoff) / max(fwidth(m.a), 0.001) + 0.5); a *= Facing(i.ws, i.n); clip(a - 0.02);
                RowSurface s; float own = frac(sin(dot(UNITY_MATRIX_M._m03_m23, float2(12.99, 78.23))) * 43758.5) - 0.5; // no two trees share one green
                float tone = saturate(i.c.b + own * 0.5);
                s.albedo = m.rgb * _Color.rgb * lerp(float3(0.72, 0.82, 0.88), float3(1.32, 1.16, 0.84), tone) * (1 + own * 0.25) * lerp(1 - _Root, 1, i.c.r);
                s.normal = _Relief > 0 ? Shape(normalize(i.n), i.ws, i.uv, front) : normalize(i.n); s.smoothness = 0.12; s.occlusion = lerp(0.22, 1, i.c.r); s.translucency = _Translucency * i.c.r;
                return half4(RowMirrorFog(RowLight(s, i.ws, GetNormalizedScreenSpaceUV(i.cs)), i.ws), a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex SV
            #pragma fragment SF
            float3 _LightDirection;
            V SV(A i) { V o = Vert(i); o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.ws, _LightDirection, _LightDirection))); return o; }
            half4 SF(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment D
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            half4 D(V i) : SV_Target { LODFadeCrossFade(i.cs); ClipHull(i.ws); clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * Facing(i.ws, i.n) - _Cutoff); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DN
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            half4 DN(V i) : SV_Target { LODFadeCrossFade(i.cs); ClipHull(i.ws); clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * Facing(i.ws, i.n) - _Cutoff); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
