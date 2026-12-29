Shader "Rowing/Realistic Water Physical"
{
    Properties
    {
        [Header(Wind ripples)]
        [NoScaleOffset] _RippleBroad ("Broad ripples (plain colour, not packed)", 2D) = "bump" {}
        [NoScaleOffset] _RippleFine ("Fine ripples", 2D) = "bump" {}
        _RippleSize ("Metres per tile (broad, fine, finest)", Vector) = (5.3, 1.7, 0.61, 0)
        _RippleStrength ("Strength (broad, fine, finest)", Vector) = (0.10, 0.08, 0.05, 0)
        _RippleSpeed ("Metres per second", Range(0, 1)) = 0.16
        _Current ("River current along X and Z", Vector) = (0, 0.12, 0, 0)

        [Header(Water colour)]
        _Extinction ("Light absorbed per metre (red, green, blue)", Vector) = (1.6, 0.55, 0.42, 0)
        _Scatter ("Colour of deep water", Color) = (0.015, 0.060, 0.062, 1)
        _Refraction ("Bending of the riverbed", Range(0, 1)) = 0.35
        _ShoreFade ("Metres of depth over which the edge fades in", Range(0.001, 0.3)) = 0.05

        [Header(Reflection)]
        _DistortionStrength ("Ripples in reflections", Range(0, 2)) = 1
        _ReflectionReach ("Typical metres to what is mirrored", Float) = 18
        _Roughness ("Surface roughness", Range(0.01, 0.4)) = 0.05
        _SunGlint ("Sun glint", Range(0, 4)) = 1

        [Header(Light through waves)]
        _SssColor ("Glow colour", Color) = (0.10, 0.42, 0.32, 1)
        _SssStrength ("Glow strength", Range(0, 4)) = 0.6
        _SssPower ("Glow tightness", Range(1, 16)) = 4

        [Header(Foam)]
        [NoScaleOffset] _FoamMap ("Bubbles (R) cover (G)", 2D) = "black" {}
        _ShoreFoam ("Foam where water meets land", Range(0, 1)) = 0.35
        _ShoreFoamDepth ("Metres of depth it reaches", Range(0.01, 0.6)) = 0.10
        _CrestFoam ("Foam on high crests", Range(0, 1)) = 0

        [Header(Caustics)]
        [NoScaleOffset] _CausticMap ("Focused light (square root)", 2D) = "gray" {}
        _CausticSize ("Metres per tile", Float) = 2.6
        _CausticStrength ("Strength", Range(0, 3)) = 1
        _CausticDepth ("Metres of depth it reaches", Range(0.1, 6)) = 1.6
        _CausticSplit ("Colour split", Range(0, 0.02)) = 0.0018

        [Header(Minimap)]
        _MapColor ("Colour seen by the map camera", Color) = (0.10, 0.34, 0.52, 1)
    }
    SubShader
    {
        // Drawn first among transparents, so it can see the riverbed behind it.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Assets/Art/Realism/RowingCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "GerstnerWaves.hlsl"
            TEXTURE2D(_RippleBroad); SAMPLER(sampler_RippleBroad); TEXTURE2D(_RippleFine); TEXTURE2D(_FoamMap); SAMPLER(sampler_FoamMap); TEXTURE2D(_CausticMap);
            TEXTURE2D(_PlanarReflection); SAMPLER(sampler_PlanarReflection);
            CBUFFER_START(UnityPerMaterial)
                float4 _RippleSize, _RippleStrength, _Current, _Extinction, _Scatter, _SssColor, _MapColor;
                float _RippleSpeed, _Refraction, _ShoreFade, _DistortionStrength, _ReflectionReach, _Roughness, _SunGlint, _SssStrength, _SssPower;
                float _ShoreFoam, _ShoreFoamDepth, _CrestFoam, _CausticSize, _CausticStrength, _CausticDepth, _CausticSplit;
            CBUFFER_END
            float4x4 _PlanarMatrix; // world to the mirror picture
            float4 _PlanarParams;   // x: a picture exists for this camera, y: its height in pixels
            float4x4 _RowBoat;      // world to boat, so water never shows inside the hull
            float4 _RowBoatMotion;  // x: speed, yz: heading
            float4 _RowRipples[12]; // xy: place, z: start time, w: strength

            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                // Centroid: at smoothed edges plain values are guessed beyond the surface, even behind the camera, and flash white.
                float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid float3 n : TEXCOORD1; centroid float4 rest : TEXCOORD2; // xy: resting place, z: crest, w: fog
                UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
            };
            V Vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(i.p.xyz); GerstnerPoint g = GerstnerAt(ws.xz);
                o.ws = ws + g.offset; o.n = g.normal; o.cs = TransformWorldToHClip(o.ws); o.rest = float4(ws.xz, g.crest, ComputeFogFactor(o.cs.z)); return o;
            }

            float2 Turn(float2 p, float2 cs) { return float2(p.x * cs.x - p.y * cs.y, p.x * cs.y + p.y * cs.x); }
            // Slope from one ripple map. Turned back into world directions, because the map itself is turned.
            float2 Ripple(TEXTURE2D_PARAM(map, smp), float2 p, float size, float2 cs, float2 drift)
            {
                float3 n = SAMPLE_TEXTURE2D(map, smp, (Turn(p, cs) + drift) / size).xyz * 2 - 1;
                return Turn(n.xy, float2(cs.x, -cs.y));
            }
            // Three pairs of maps, each turned and drifting its own way, so no pattern ever repeats on the eye.
            // xy: all of them, zw: only the broad ones.
            float4 Ripples(float2 p)
            {
                float t = _Time.y * _RippleSpeed; p -= _Current.xy * _Time.y;
                float calm = lerp(0.35, 1.45, smoothstep(0.25, 0.75, RowNoise(float3(p * 0.075, _Time.y * 0.04)))); // cat's paws of wind
                float2 s = 0;
                s += (Ripple(TEXTURE2D_ARGS(_RippleBroad, sampler_RippleBroad), p, _RippleSize.x, float2(0.9553, 0.2955), float2(t, t * 0.4)) + Ripple(TEXTURE2D_ARGS(_RippleBroad, sampler_RippleBroad), p, _RippleSize.x * 0.73, float2(-0.5048, 0.8632), float2(-t * 0.7, t))) * _RippleStrength.x;
                float2 broad = s;
                s += (Ripple(TEXTURE2D_ARGS(_RippleFine, sampler_RippleBroad), p, _RippleSize.y, float2(0.3624, -0.9320), float2(t * 1.3, -t * 0.6)) + Ripple(TEXTURE2D_ARGS(_RippleFine, sampler_RippleBroad), p, _RippleSize.y * 0.81, float2(-0.8776, -0.4794), float2(-t, -t * 1.1))) * _RippleStrength.y;
                s += (Ripple(TEXTURE2D_ARGS(_RippleFine, sampler_RippleBroad), p, _RippleSize.z, float2(0.7648, 0.6442), float2(t * 0.9, t * 1.5)) + Ripple(TEXTURE2D_ARGS(_RippleBroad, sampler_RippleBroad), p, _RippleSize.z * 1.9, float2(0.0707, 0.9975), float2(t * 0.8, -t))) * _RippleStrength.z;
                return float4(s, broad) * calm;
            }

            // Half-width of the hull where this height cuts it. Must match Skin() in RowingBoatModel.cs.
            float HullAt(float3 b)
            {
                float along = (b.z + 0.25) / 2.18, keel = -0.62 + 0.50 * pow(saturate((b.z - 0.9) / 1.05), 2.2), sheer = 0.08 + 0.24 * along * along;
                float u = pow(saturate((b.y - keel) / (sheer - keel)), 0.625); return RowHullWidth(b.z) * (1 - pow(1 - u, 2.2));
            }

            // What is mirrored in one direction: a point out along the ray, looked up in the mirror picture.
            float3 Mirror(float3 ws, float3 r, float lod)
            {
                r.y = max(abs(r.y), 0.004);
                float4 q = mul(_PlanarMatrix, float4(ws + r * _ReflectionReach, 1)); float2 uv = q.xy / max(q.w, 1e-3) * 0.5 + 0.5;
                uv.x = 1 - abs(1 - abs(uv.x)); // fold back at the sides, where the bank goes on
                float inside = _PlanarParams.x > 0.5 && q.w > 0 ? saturate(min(uv.y, 1 - uv.y) * 40 + 1) : 0;
                float3 c = min(SAMPLE_TEXTURE2D_LOD(_PlanarReflection, sampler_PlanarReflection, uv, lod).rgb, 8);
                [branch] if (inside < 1) c = lerp(RowSky(r), c, inside);
                return c;
            }

            float3 Caustics(float3 bed, float under, float dist)
            {
                // Follow the sunbeam back from the bed to where it entered the water.
                float3 beam = refract(-_RowSun.xyz, float3(0, 1, 0), 1 / 1.333); float2 entry = bed.xz - beam.xz * (under / max(-beam.y, 0.2));
                float t = _Time.y * 0.045, lod = max(0, log2(dist * 0.35)); float2 a = entry / _CausticSize + float2(t, t * 0.6), b = Turn(entry, float2(0.8, 0.6)) / (_CausticSize * 1.27) + float2(-t * 0.8, t);
                float2 split = float2(_CausticSplit, _CausticSplit * 0.6); float3 one, two;
                #define CAUSTIC(at) SAMPLE_TEXTURE2D_LOD(_CausticMap, sampler_RippleBroad, at, lod)
                one = float3(CAUSTIC(a + split).r, CAUSTIC(a).g, CAUSTIC(a - split).b); two = float3(CAUSTIC(b + split).r, CAUSTIC(b).g, CAUSTIC(b - split).b);
                float3 c = min(one, two); c = c * c * 6 * 1.75; // two moving nets: light is only strong where both agree
                return lerp(1, c, saturate(under * 7) * exp(-under / _CausticDepth) * _CausticStrength);
            }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (unity_OrthoParams.w > 0.5) return half4(_MapColor.rgb, 1);
                float3 b = mul(_RowBoat, float4(i.ws, 1)).xyz; float hull = HullAt(b);
                if (_RowBoat._m33 > 0.5 && abs(b.x) < hull && b.z > -1.86 && b.z < 1.92) discard;

                float3 cam = GetCameraPositionWS(), v = i.ws - cam; float dist = length(v); v /= dist;
                float3 swell = normalize(i.n); float2 slope = -swell.xz / swell.y; float4 ripples = Ripples(i.rest.xy); float2 ripple = ripples.xy, coarse = slope - ripples.zw * 0.6;
                slope -= ripple;
                // Bow wave and stern churn follow the boat and grow with speed.
                float speed = saturate(_RowBoatMotion.x / 5); float aside = abs(b.x) - 0.9 - max(1.5 - b.z, 0) * 0.34;
                float wake = exp(-aside * aside * 5) * smoothstep(-9, -1, b.z) * smoothstep(1.85, 0.9, b.z) * speed;
                slope += (_RowBoatMotion.zy * float2(1, -1) * sign(b.x)) * wake * cos(aside * 7 + _Time.y * 3 + RowNoise(float3(i.ws.xz * 1.1, _Time.y * 0.3)) * 5) * 0.17;
                // Rings spread from each blade.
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
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws)); shadow = lerp(shadow, 1, GetMainLightShadowFade(i.ws));
                Light sun = GetMainLight(); float3 sunlight = _RowSunColor.rgb * shadow;

                // ---- Refraction: the bed seen through the surface, never anything standing in front of it.
                float2 uv = GetNormalizedScreenSpaceUV(i.cs); float eye = max(-TransformWorldToView(i.ws).z, _ProjectionParams.y); // not cs.w, which has the same fault
                float straightDepth = SampleSceneDepth(uv), straight = LinearEyeDepth(straightDepth, _ZBufferParams);
                // The finest ripples only shimmer; bending by them would shred the bed into noise.
                float2 made = slope + ripple - (coarse + ripples.zw * 0.6), lens = -(coarse + made * 0.4 - (ripple - ripples.zw) * 0.12);
                lens /= max(1, length(lens) * 4);
                float2 bent = uv + mul((float3x3)UNITY_MATRIX_V, float3(lens.x, 0, lens.y)).xy * _Refraction * saturate((straight - eye) * 2) / max(eye, 1.5);
                float bedDepth = SampleSceneDepth(bent), behind = LinearEyeDepth(bedDepth, _ZBufferParams);
                if (behind < eye) { bent = uv; bedDepth = straightDepth; behind = straight; }
                // Smoothed edges can report something in front of the water. Treat those pixels as deep water.
                bool blocked = behind < eye; float path = blocked ? 4 : (behind - eye) * dist / eye;
                float3 bed = ComputeWorldSpacePosition(bent, bedDepth, UNITY_MATRIX_I_VP); float under = blocked ? 2 : max(i.ws.y - bed.y, 0);
                float3 light = Caustics(bed, under, dist); light = lerp(1, light, shadow * saturate(_RowSun.y * 3));

                // ---- Beer-Lambert: red goes first, blue travels furthest. Sunlight also crosses the water on its way down.
                float3 through = SampleSceneColor(bent) * light * exp(-(path + under * 0.6) * _Extinction.rgb);
                float3 body = _Scatter.rgb * (RowAmbient(float3(0, 1, 0)) * 1.5 + sunlight * (0.25 + 0.75 * saturate(_RowSun.y)) * 0.6) * (1 - exp(-path * _Extinction.rgb));

                // ---- Reflection. Ripples smaller than a pixel still blur the picture, mostly up and down.
                float3 level = normalize(float3(n.x * _DistortionStrength, 1, n.z * _DistortionStrength));
                float unseen = saturate(dist / 70), sigma = (_Roughness + dot(_RippleStrength.xyz, float3(0.3, 0.6, 0.9)) * unseen) * 0.75, lod = clamp(log2(1 + sigma * _PlanarParams.y * 0.05), 0, 4);
                float2 toEye = -normalize(v.xz + 1e-5); float noise = (InterleavedGradientNoise(i.cs.xy, 0) - 0.5) * 0.35; float3 mirror = 0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float lean = ((k + 0.5 + noise) / 6 - 0.5) * 2 * sigma; float3 m = normalize(level + float3(toEye.x, 0, toEye.y) * lean);
                    mirror += Mirror(i.ws, reflect(v, m), lod);
                }
                mirror /= 6;
                // Schlick, F0 = 0.02 for water. Rough water far away never becomes a perfect mirror.
                float facing = saturate(dot(n, -v)); float fresnel = 0.02 + 0.98 * pow(1 - max(facing, sigma * 0.55), 5);
                float3 c = lerp(through + body, mirror, fresnel);

                // ---- Light glowing through thin crests against the sun.
                float crest = saturate((i.rest.z - 0.45) * 1.8) + saturate(dot(ripple, ripple) * 6) * 0.25;
                c += _SssColor.rgb * sunlight * pow(saturate(dot(v, normalize(sun.direction + float3(0, -sun.direction.y * 0.7, 0)))), _SssPower) * crest * _SssStrength * (1 - fresnel) * 0.25;

                // ---- GGX sun glint.
                float3 h = normalize(_RowSun.xyz - v); float a = max(_Roughness * _Roughness + unseen * sigma * 0.12, 0.0016), nh = saturate(dot(n, h)), nl = saturate(dot(n, _RowSun.xyz)), vh = saturate(dot(h, -v));
                float d = nh * nh * (a * a - 1) + 1, D = a * a / (PI * d * d), Vis = 0.5 / max(nl * sqrt(facing * facing * (1 - a * a) + a * a) + facing * sqrt(nl * nl * (1 - a * a) + a * a), 1e-3), F = 0.02 + 0.98 * pow(1 - vh, 5);
                c += min(sunlight * D * Vis * F * nl * _SunGlint, 14);

                // ---- Foam: rafts of real bubbles, wherever water has been broken.
                float2 fp = i.rest.xy - _Current.xy * _Time.y; float2 push = ripple * 0.35;
                float4 f1 = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, fp / 1.35 + push), f2 = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, Turn(fp, float2(0.6, 0.8)) / 3.1 + push * 0.5 + _Time.y * 0.01);
                float cover = f1.g * 0.55 + f2.g * 0.45, bubbles = max(f1.r, f2.r * 0.8);
                float straightUnder = straight < eye ? 9 : (straight - eye) * dist / eye * abs(v.y);
                float lap = 0.5 + 0.5 * sin(_Time.y * 1.1 + RowNoise(float3(i.rest.xy * 0.4, 0)) * 12), shore = saturate(1 - straightUnder / (_ShoreFoamDepth * lerp(0.6, 1.3, lap)));
                float aft = max(1.4 - b.z, 0), fresh = exp(-aft * 0.40); // foam dies away behind the boat
                float stern = exp(-b.x * b.x * 2.6) * smoothstep(-7.5, -1.7, b.z) * step(b.z, -1.6) * speed * exp((b.z + 1.7) * 0.42);
                float edge = saturate(1 - (abs(b.x) - hull - 0.02) * 4) * step(abs(b.z), 1.9) * (0.05 + speed * 0.7);
                float broken = max(max(wake * fresh, stern), max(edge, saturate(stir) * 0.8));
                broken = max(broken, max(shore * _ShoreFoam * smoothstep(0.30, 0.65, RowNoise(float3(i.rest.xy * 0.5, _Time.y * 0.12))), saturate((i.rest.z - 0.86) * 7) * _CrestFoam));
                float foam = saturate((cover - (1 - broken * 0.95)) * 2.1 + broken * 0.10); foam *= lerp(saturate(bubbles * 1.6 + foam * foam * 0.35), 1, saturate(dist / 25)) * saturate(broken * 5);
                c = lerp(c, 0.62 * (RowAmbient(float3(0, 1, 0)) + sunlight * saturate(_RowSun.y) * 0.9), saturate(foam) * 0.9);

                // ---- Soft edge: right at the shore the water is thinner than a film, so the stones show unchanged.
                float film = smoothstep(0, _ShoreFade, straightUnder); c = lerp(SampleSceneColor(uv), c, max(film, saturate(foam)));
                float4 fog = RowFog(i.ws, i.cs.xy, 14); c = c * fog.a + fog.rgb;
                return half4(MixFog(c, i.rest.w), 1);
            }
            ENDHLSL
        }
    }
}
