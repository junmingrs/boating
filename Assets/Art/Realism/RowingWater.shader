Shader "Rowing/Realistic Water"
{
    Properties
    {
        _DeepColor ("Deep water", Color) = (0.045, 0.085, 0.060, 1)
        _Murk ("Light absorbed per metre", Vector) = (1.7, 1.15, 1.5, 0)
        _Waves ("Wave strength", Range(0, 1)) = 0.5
        _MapColor ("Minimap colour", Color) = (0.10, 0.34, 0.52, 1)
    }
    SubShader
    {
        // Drawn first among transparents so it can see the riverbed and reflect the banks.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Name "Water" Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "RowingCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor, _Murk, _MapColor; float _Waves;
            CBUFFER_END
            float4x4 _RowBoat;     // world to boat, so water never shows inside the hull
            float4 _RowBoatMotion; // x: speed, yz: heading
            float4 _RowRipples[12]; // xy: place, z: start time, w: strength
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 flow : TEXCOORD1; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0) { V o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); o.flow = uv; return o; }

            float2 Slope(float2 p, float far)
            {
                float2 g = 0; float t = _Time.y;
                // Crossing wave trains with irrational angles never line up into a visible pattern.
                float a = 0.7, f = 0.9, h = 0.030;
                for (int k = 0; k < 9; k++)
                {
                    float2 d = float2(cos(a), sin(a)); float phase = dot(p, d) * f + t * sqrt(9.8 * f) * 0.55 + sin(dot(p, d.yx) * f * 0.31 + k) * 1.4;
                    float keep = saturate(1.4 - far * f * 0.006); g += d * cos(phase) * h * f * keep; a += 2.399; f *= 1.55; h *= 0.60;
                }
                float patch = RowNoise(float3(p * 0.06, t * 0.05)); // calm and breezy areas
                return g * _Waves * lerp(0.45, 1.6, patch);
            }

            // Half-width of the hull where this height cuts it. Must match Skin() in RowingBoatModel.cs.
            float HullAt(float3 b)
            {
                float along = (b.z + 0.25) / 2.18, keel = -0.62 + 0.50 * pow(saturate((b.z - 0.9) / 1.05), 2.2), sheer = 0.08 + 0.24 * along * along;
                float u = pow(saturate((b.y - keel) / (sheer - keel)), 0.625); return RowHullWidth(b.z) * (1 - pow(1 - u, 2.2));
            }

            half4 Frag(V i) : SV_Target
            {
                if (unity_OrthoParams.w > 0.5) return half4(_MapColor.rgb, 1);
                float3 b = mul(_RowBoat, float4(i.ws, 1)).xyz; float hull = HullAt(b);
                if (abs(b.x) < hull && b.z > -1.86 && b.z < 1.92) discard;

                float3 cam = GetCameraPositionWS(), v = i.ws - cam; float dist = length(v); v /= dist;
                float2 slope = Slope(i.ws.xz, dist);
                // Bow wave and stern churn follow the boat and grow with speed.
                float speed = saturate(_RowBoatMotion.x / 5); float aside = abs(b.x) - 0.9 - max(1.5 - b.z, 0) * 0.34;
                float wake = exp(-aside * aside * 5) * smoothstep(-9, -1, b.z) * smoothstep(1.85, 0.9, b.z) * speed;
                slope += (_RowBoatMotion.zy * float2(1, -1) * sign(b.x)) * wake * cos(aside * 7 + _Time.y * 3 + RowNoise(float3(i.ws.xz * 1.1, _Time.y * 0.3)) * 5) * 0.17;
                // Rings spread from each blade. They bend the reflections, as real ripples do.
                float stir = 0;
                if (dot(b.xz, b.xz) < 100)
                    for (int o = 0; o < 12; o++)
                    {
                        float age = _Time.y - _RowRipples[o].z; float2 to = i.ws.xz - _RowRipples[o].xy; float away = length(to);
                        if (_RowRipples[o].w <= 0 || age < 0 || age > 4 || away > 4) continue;
                        float front = away - 0.10 - 0.60 * age, spread = 1 + age * 1.6;
                        float ring = exp(-front * front * 26 / spread) * exp(-age * 0.95) * _RowRipples[o].w * saturate(4 - away);
                        slope += to / max(away, 0.02) * sin(front * 24 / sqrt(spread)) * ring * 0.42;
                        stir += _RowRipples[o].w * exp(-away * away * 14 / spread) * exp(-age * 1.5);
                    }
                float3 n = normalize(float3(-slope.x, 1, -slope.y));

                float2 uv = GetNormalizedScreenSpaceUV(i.cs); float eye = i.cs.w;
                float2 bent = uv + n.xz * 0.35 / max(eye, 1.5);
                float behind = LinearEyeDepth(SampleSceneDepth(bent), _ZBufferParams);
                if (behind < eye) { bent = uv; behind = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }
                // Smoothed edges can report something in front of the water. Negative depth would brighten without
                // limit and flood the screen through bloom, so treat those pixels as deep water.
                float path = behind < eye ? 4 : (behind - eye) * dist / eye;
                float3 through = SampleSceneColor(bent) * exp(-path * _Murk.rgb);
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws)); shadow = lerp(shadow, 1, GetMainLightShadowFade(i.ws));
                float3 body = _DeepColor.rgb * (RowAmbient(float3(0, 1, 0)) * 1.6 + _RowSunColor.rgb * shadow * 0.35) * (1 - exp(-path * _Murk.rgb));

                // Trace the reflected ray through the depth buffer to find banks and trees, else use the sky.
                float3 r = reflect(v, normalize(float3(n.x * 0.75, 1, n.z * 0.75))); r.y = abs(r.y);
                // Low rays that leave the screen would hit forest, not open sky.
                float3 mirror = lerp(RowAmbient(float3(0, 1, 0)) * float3(0.24, 0.30, 0.20) + _RowHorizon.rgb * 0.10, RowSky(r), smoothstep(0.10, 0.42, r.y + n.x * 0.5)); float jitter = InterleavedGradientNoise(i.cs.xy, 0), t0 = 0;
                for (int k = 1; k <= 28; k++)
                {
                    float t = 0.4 * pow(1.23, k - jitter); float4 q = TransformWorldToHClip(i.ws + r * t);
                    if (q.w <= 0) break;
                    float2 s = q.xy / q.w * float2(0.5, 0.5 * _ProjectionParams.x) + 0.5; if (any(s < 0) || any(s > 1)) break;
                    float gap = q.w - LinearEyeDepth(SampleSceneDepth(s), _ZBufferParams);
                    if (gap > 0 && gap < (t - t0) * 1.8 + 1.4)
                    {
                        float2 e = smoothstep(0, 0.16, s) * smoothstep(0, 0.16, 1 - s);
                        mirror = lerp(mirror, SampleSceneColor(s), e.x * e.y); break;
                    }
                    t0 = t;
                }
                float fresnel = 0.02 + 0.98 * pow(1 - saturate(dot(n, -v)), 5);
                float3 c = lerp(through + body, mirror, fresnel);
                // Sun glints: rougher with distance, because far waves are smaller than a pixel.
                float3 h = normalize(_RowSun.xyz - v); float power = lerp(900, 90, saturate(dist / 60));
                c += _RowSunColor.rgb * pow(saturate(dot(n, h)), power) * power * 0.005 * shadow * fresnel * 1.8;

                // Foam is a net of thin threads around holes, thick only where water has just been broken.
                float churn = RowFbm(float3(i.ws.xz * 3.2, _Time.y * 0.5), 4), fine = RowNoise(float3(i.ws.xz * 23, _Time.y * 1.3));
                float2 drift = i.ws.xz + (churn - 0.45) * 0.35;
                float net = 1 - min(abs(RowNoise(float3(drift * 6.5, _Time.y * 0.3)) * 2 - 1), abs(RowNoise(float3(drift * 13 + 4, _Time.y * 0.5)) * 2 - 1) * 1.1);
                net = net * 0.42 + churn * 0.62 + (fine - 0.5) * 0.22; // mostly froth and bubbles, joined by threads
                float shore = saturate(1 - path * abs(v.y) / 0.10), foam = shore * smoothstep(0.62, 0.92, net) * smoothstep(0.35, 0.65, RowNoise(i.ws * 0.55 + _Time.y * 0.12)) * 0.45;
                float aft = max(1.4 - b.z, 0), fresh = exp(-aft * 0.40); // foam dies away behind the boat
                float stern = exp(-b.x * b.x * 2.6) * smoothstep(-7.5, -1.7, b.z) * step(b.z, -1.6) * speed * exp((b.z + 1.7) * 0.42);
                float edge = saturate(1 - (abs(b.x) - hull - 0.02) * 4) * step(abs(b.z), 1.9) * (0.08 + speed * 0.7);
                float broken = max(max(wake * fresh, stern), max(edge, saturate(stir) * 0.8));
                foam += smoothstep(0.98 - broken * 0.42, 1.30 - broken * 0.40, net) * saturate(broken * 1.6) * 0.80;
                foam = saturate(foam) * lerp(0.45, 1, fine);
                c = lerp(c, 0.75 * (RowAmbient(float3(0, 1, 0)) + _RowSunColor.rgb * shadow * 0.45), foam);
                float4 fog = RowFog(i.ws, i.cs.xy, 14);
                return half4(c * fog.a + fog.rgb, 1);
            }
            ENDHLSL
        }
    }
}
