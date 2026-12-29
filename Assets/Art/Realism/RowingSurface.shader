Shader "Rowing/Realistic Surface"
{
    Properties
    {
        _BaseMap ("Colour (RGB) Height (A)", 2D) = "gray" {}
        _TopMap ("Covering on flat ground", 2D) = "gray" {}
        _ShoreMap ("Shore gravel", 2D) = "gray" {}
        _SoilMap ("Forest soil under trees", 2D) = "gray" {}
        _MudMap ("Mud above the shore gravel", 2D) = "gray" {}
        _BaseBump ("Bumps", 2D) = "bump" {}
        _TopBump ("Bumps of covering", 2D) = "bump" {}
        _ShoreBump ("Bumps of gravel", 2D) = "bump" {}
        _SoilBump ("Bumps of forest soil", 2D) = "bump" {}
        _MudBump ("Bumps of mud", 2D) = "bump" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Tiling ("Tiles per metre", Float) = 0.4
        _Relief ("Bump strength", Range(0, 2)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Coat ("Varnish coat", Range(0, 1)) = 0
        _Top ("Covering amount", Range(0, 1)) = 0
        _Shore ("Shore gravel amount", Range(0, 1)) = 0
        _Wind ("Wind sway (metres, vertex colour g)", Range(0, 0.5)) = 0
        [Toggle] _Land ("Landscape (vertex colour g holds erosion)", Float) = 0
        [Toggle] _Layers ("Landscape in layers: meadow, soil (vertex colour b: inside a grove), mud", Float) = 0
        [Toggle] _UseUV ("Use mesh UVs instead of three-sided projection", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RowingCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_TopMap); TEXTURE2D(_ShoreMap); TEXTURE2D(_BaseBump); TEXTURE2D(_TopBump); TEXTURE2D(_ShoreBump);
        TEXTURE2D(_SoilMap); TEXTURE2D(_SoilBump); TEXTURE2D(_MudMap); TEXTURE2D(_MudBump);
        CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Tiling, _Relief, _Smoothness, _Top, _Shore, _UseUV, _Coat, _Land, _Wind, _Layers;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; };
        struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 c : COLOR; float3 os : TEXCOORD3; float3 on : TEXCOORD4; };
        V Vert(A i)
        {
            V o; o.ws = RowSway(TransformObjectToWorld(i.p.xyz), i.c.g * _Wind); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
            // Moving objects keep their pattern because projection happens in object space.
            float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
            o.os = i.p.xyz * scale; o.on = i.n; o.uv = i.uv; o.c = i.c; return o;
        }
        float4 Tri(TEXTURE2D_PARAM(map, smp), float3 p, float3 w)
        { return SAMPLE_TEXTURE2D(map, smp, p.zy) * w.x + SAMPLE_TEXTURE2D(map, smp, p.xz) * w.y + SAMPLE_TEXTURE2D(map, smp, p.xy) * w.z; }
        // Bump maps are plain colour (not packed): blurred mips come out shorter, which tells how rough the area is.
        float3 Bump(TEXTURE2D_PARAM(map, smp), float2 uv) { return SAMPLE_TEXTURE2D(map, smp, uv).xyz * 2 - 1; }
        float3 TriBump(TEXTURE2D_PARAM(map, smp), float3 p, float3 w, float3 n, float strength, out float flat)
        {
            float3 a = Bump(TEXTURE2D_ARGS(map, smp), p.zy), b = Bump(TEXTURE2D_ARGS(map, smp), p.xz), c = Bump(TEXTURE2D_ARGS(map, smp), p.xy);
            flat = length(a) * w.x + length(b) * w.y + length(c) * w.z;
            return normalize(n + strength * (float3(0, a.y, a.x) * w.x + float3(b.x, 0, b.y) * w.y + float3(c.x, c.y, 0) * w.z) / max(0.35, a.z * w.x + b.z * w.y + c.z * w.z));
        }
        // How much of one layer lies over another. Its high parts poke through first, so borders follow leaves and stones.
        // Always 0 below amount 0.07 and 1 above 0.98, so nothing needs sampling there.
        float Over(float amount, float under, float over, float soft) { return saturate(((amount * 2 - 1) * 2 + over - under) / soft * 0.5 + 0.5); }
        // A scan lying flat on the land. Two copies, turned and sized differently, take turns so the pattern never repeats.
        // dx and dy say how p changes across the screen: given by hand, sampling is safe inside branches.
        float4 Scan(TEXTURE2D_PARAM(map, smp), TEXTURE2D(bump), float2 p, float2 dx, float2 dy, float pick, float soft, bool mirror, out float3 b)
        {
            float2x2 turn = float2x2(0.8, -0.6, 0.6, 0.8);
            float4 c1 = 0, c2 = 0; float3 b1 = float3(0, 0, 1), b2 = float3(0, 0, 1);
            if (mirror) pick = 0;
            UNITY_BRANCH if (pick < 0.98)
            {
                c1 = SAMPLE_TEXTURE2D_GRAD(map, smp, p, dx, dy);
                UNITY_BRANCH if (!mirror) b1 = SAMPLE_TEXTURE2D_GRAD(bump, smp, p, dx, dy).xyz * 2 - 1;
            }
            UNITY_BRANCH if (pick > 0.07)
            {
                float2 q = mul(turn, p) * 0.83 + 0.4, qx = mul(turn, dx) * 0.83, qy = mul(turn, dy) * 0.83;
                c2 = SAMPLE_TEXTURE2D_GRAD(map, smp, q, qx, qy);
                b2 = SAMPLE_TEXTURE2D_GRAD(bump, smp, q, qx, qy).xyz * 2 - 1;
                b2.xy = mul(b2.xy, turn); // turned back, because the light does not turn with the picture
            }
            float k = Over(pick, c1.a, c2.a, soft);
            b = lerp(b1, b2, k); return lerp(c1, c2, k);
        }
        // Rock projected from three sides, like Tri and TriBump, but sides that hardly face the surface are not sampled at all.
        float4 Rock(float3 p, float3 dx, float3 dy, float3 w, bool mirror, out float3 push, out float flat)
        {
            float4 c = 0; float3 b, sum = 0; float up = 0; flat = 0;
            w = max(w - 0.01, 0); w /= w.x + w.y + w.z;
            UNITY_BRANCH if (w.x > 0)
            {
                c += SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, p.zy, dx.zy, dy.zy) * w.x;
                b = float3(0, 0, 1); UNITY_BRANCH if (!mirror) b = SAMPLE_TEXTURE2D_GRAD(_BaseBump, sampler_BaseMap, p.zy, dx.zy, dy.zy).xyz * 2 - 1;
                sum += float3(0, b.y, b.x) * w.x; up += b.z * w.x; flat += length(b) * w.x;
            }
            UNITY_BRANCH if (w.y > 0)
            {
                c += SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, p.xz, dx.xz, dy.xz) * w.y;
                b = float3(0, 0, 1); UNITY_BRANCH if (!mirror) b = SAMPLE_TEXTURE2D_GRAD(_BaseBump, sampler_BaseMap, p.xz, dx.xz, dy.xz).xyz * 2 - 1;
                sum += float3(b.x, 0, b.y) * w.y; up += b.z * w.y; flat += length(b) * w.y;
            }
            UNITY_BRANCH if (w.z > 0)
            {
                c += SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, p.xy, dx.xy, dy.xy) * w.z;
                b = float3(0, 0, 1); UNITY_BRANCH if (!mirror) b = SAMPLE_TEXTURE2D_GRAD(_BaseBump, sampler_BaseMap, p.xy, dx.xy, dy.xy).xyz * 2 - 1;
                sum += float3(b.x, b.y, 0) * w.z; up += b.z * w.z; flat += length(b) * w.z;
            }
            push = sum / max(0.35, up); return c;
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            half4 Frag(V i) : SV_Target
            {
                LODFadeCrossFade(i.cs);
                float3 n = normalize(i.n), skin = n, on = normalize(i.on), w = pow(abs(on), 5); w /= w.x + w.y + w.z;
                float4 m; float tile = _Tiling, flat; float3 bumped;
                float far = length(i.ws - GetCameraPositionWS());
                bool layers = _Layers > 0.5 && _Land > 0.5; float2 across = ddx(i.ws.xz), down = ddy(i.ws.xz);
                if (_UseUV > 0.5)
                {
                    float2 uv = i.uv * tile; m = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                    float3 b = Bump(TEXTURE2D_ARGS(_BaseBump, sampler_BaseMap), uv); flat = length(b);
                    // The directions of u and v on the surface, from how they change across the screen.
                    float3 dx = ddx(i.ws), dy = ddy(i.ws); float2 ux = ddx(uv), uy = ddy(uv);
                    float3 r1 = cross(dy, n), r2 = cross(n, dx), t = r1 * ux.x + r2 * uy.x, v = r1 * ux.y + r2 * uy.y;
                    float size = sign(dot(dx, r1)) * rsqrt(max(max(dot(t, t), dot(v, v)), 1e-20));
                    bumped = normalize(n * max(b.z, 0.35) + (t * b.x + v * b.y) * size * _Relief);
                }
                else if (layers)
                {
                    bool mirror = _PlanarPass.x > 0.5;
                    float3 p = i.os * tile, dx = ddx(p), dy = ddy(p), push1 = 0, push2 = 0, fold = 0; float4 c1 = 0, c2 = 0; float flat1 = 1, flat2 = 1, f3, bright = 0.55;
                    float pick = mirror ? 0 : smoothstep(0.38, 0.62, RowNoise(i.ws * 0.55 + 31));
                    UNITY_BRANCH if (pick < 0.98) c1 = Rock(p, dx, dy, w, mirror, push1, flat1);
                    // The second copy is turned half round and 1.4 times larger; its bumps then push the other way.
                    UNITY_BRANCH if (pick > 0.07) { c2 = Rock(0.37 - p * 0.71, -0.71 * dx, -0.71 * dy, w, mirror, push2, flat2); push2 = -push2; }
                    float k = Over(pick, c1.a, c2.a, 0.5);
                    // One very large copy varies the brightness and gives folds that still show from far away.
                    UNITY_BRANCH if (!mirror) bright = Rock(p * 0.15 + 0.6, dx * 0.15, dy * 0.15, w, false, fold, f3).a; // 0.55 is its average
                    m = lerp(c1, c2, k); m = float4(m.rgb * lerp(0.70, 1.40, bright), m.a * 0.75 + bright * 0.25); flat = lerp(flat1, flat2, k);
                    bumped = normalize(TransformObjectToWorldNormal(normalize(on + _Relief * lerp(push1, push2, k))) + 0.7 * (normalize(on + fold) - on));
                }
                else
                {
                    float3 p = i.os * tile;
                    m = Tri(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), p, w);
                    // A second, much larger layer hides repetition from far away.
                    float4 big = Tri(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), i.os.zxy * tile * 0.13 + 0.37, w.zxy);
                    float even = saturate(1 - _Land); // clothes, wood and paint keep an even colour
                    m = float4(m.rgb * lerp(lerp(0.70, 1.40, big.a), 1, even * step(_Shore, 0.001)), m.a * 0.75 + big.a * 0.25);
                    bumped = normalize(TransformObjectToWorldNormal(TriBump(TEXTURE2D_ARGS(_BaseBump, sampler_BaseMap), p, w, on, _Relief, flat)));
                    // Big folds of rock still show where the small ones have blurred away.
                    if (_Land > 0.5 && _Top > 0) { float f2; bumped = normalize(bumped + 0.7 * (TriBump(TEXTURE2D_ARGS(_BaseBump, sampler_BaseMap), p * 0.17 + 0.6, w, on, 1, f2) - on)); }
                }
                float3 albedo = m.rgb * _Color.rgb; float height = m.a, smooth = _Smoothness;
                float broad = RowNoise(i.ws * 0.11) * 0.6 + RowNoise(i.ws * 0.5) * 0.4, crease = _Land > 0.5 ? 1 - i.c.g : 0.5;
                if (_Land > 0.5) albedo *= lerp(1.12, 0.66, smoothstep(0.35, 1, crease)); // damp gullies, dry ridges
                if (layers)
                {
                    float above = i.ws.y - ROW_WATER_Y, level = saturate(n.y * 2 - 0.5);
                    // The least gravel there can be here (see below). Where it hides everything, as on the river bed, skip the rest.
                    float gravel = saturate((0.25 + (broad - 0.5) * 0.4 - i.ws.y) * 9) * level * _Shore;
                    UNITY_BRANCH if (gravel < 0.99)
                    {
                        bool mirror = _PlanarPass.x > 0.5; // the water's mirror picture gets one plain sample per layer
                        float soft = lerp(0.35, 0.7, saturate(far / 60)); // hard borders would flicker far away
                        float pick = smoothstep(0.38, 0.62, RowNoise(i.ws * 0.45 + 9)), spots = RowNoise(i.ws * 0.19 + 17), ragged = RowNoise(i.ws * 1.9 + 5);
                        // Rock shows where it is steep; on level ground only its highest parts, and only on thinly covered cliffs.
                        float cover = saturate((n.y - lerp(1.0, 0.52, _Top) + (broad - 0.5) * 0.25 - (height - 0.5) * 0.30 + (crease - 0.5) * 0.16) * 9);
                        // Mud ends 0.5 to 0.9 m above the water, and always higher than the gravel.
                        float edge = max(lerp(0.50, 0.80, smoothstep(0.30, 0.70, RowNoise(i.ws * 0.37 + 23))), 0.70 + (broad - 0.5) * 0.4) + (ragged - 0.5) * 0.18;
                        float mud = saturate((edge - above) * 4) * level * _Shore;
                        // Bare soil under trees, in damp gullies and in odd patches.
                        float soil = saturate((smoothstep(0.35, 0.85, i.c.b + (broad - 0.5) * 0.7) + smoothstep(0.60, 0.82, spots) * 0.6 + smoothstep(0.60, 0.95, crease) * 0.6) * (0.6 + 0.8 * ragged));
                        // Scans are laid at their real size: 2 m for the meadow, 1.3 m for soil and mud.
                        UNITY_BRANCH if (cover > 0.01 && mud < 0.98)
                        {
                            float4 g = 0; float3 gb = float3(0, 0, 1);
                            UNITY_BRANCH if (soil < 0.98)
                            {
                                g = Scan(TEXTURE2D_ARGS(_TopMap, sampler_BaseMap), _TopBump, i.ws.xz * 0.5, across * 0.5, down * 0.5, pick, soft, mirror, gb);
                                // Meadow colours drift between lush, dry and mossy over tens of metres.
                                g.rgb *= lerp(float3(0.82, 0.93, 0.88), float3(1.24, 1.08, 0.94), smoothstep(0.25, 0.75, RowNoise(i.ws * 0.043 + 3) * 0.65 + broad * 0.35));
                            }
                            UNITY_BRANCH if (soil > 0.07)
                            {
                                float3 sb; float4 s = Scan(TEXTURE2D_ARGS(_SoilMap, sampler_BaseMap), _SoilBump, i.ws.xz * 0.77, across * 0.77, down * 0.77, pick, soft, mirror, sb);
                                float k = Over(soil, g.a, s.a, soft); g = lerp(g, float4(s.rgb * lerp(0.80, 1.20, broad), s.a), k); gb = lerp(gb, sb, k);
                            }
                            // Beyond the planted trees, wooded slopes: dark crowns with lighter gaps, thinning out with height.
                            UNITY_BRANCH if (far > 105)
                            {
                                float crowns = RowNoise(i.ws * 0.24) * 0.6 + RowNoise(i.ws * 0.61) * 0.4, stand = smoothstep(0.30, 0.55, RowFbm(i.ws * 0.012 + 5, 3) - i.ws.y * 0.0022 + 0.12);
                                g.rgb = lerp(g.rgb, float3(0.052, 0.078, 0.042) * lerp(0.55, 1.75, crowns), stand * smoothstep(105, 190, far));
                            }
                            albedo = lerp(albedo, g.rgb, cover); height = lerp(height, g.a, cover); smooth = lerp(smooth, 0.08, cover);
                            bumped = normalize(lerp(bumped, normalize(n + float3(gb.x, 0, gb.y) * 0.8), cover)); flat = lerp(flat, length(gb), cover);
                        }
                        UNITY_BRANCH if (mud > 0.07)
                        {
                            float3 gb; float4 g = Scan(TEXTURE2D_ARGS(_MudMap, sampler_BaseMap), _MudBump, i.ws.xz * 0.77, across * 0.77, down * 0.77, pick, soft, mirror, gb);
                            // The mud scan is 0.12 higher on average than the others; that must not make it win.
                            float k = Over(mud, height, g.a - 0.12, soft), damp = 1 - smoothstep(0.20, edge, above);
                            albedo = lerp(albedo, g.rgb * lerp(1.05, 0.60, damp), k); height = lerp(height, g.a, k); smooth = lerp(smooth, lerp(0.12, 0.62, damp), k);
                            bumped = normalize(lerp(bumped, normalize(n + float3(gb.x, 0, gb.y) * 0.8), k)); flat = lerp(flat, length(gb), k);
                        }
                    }
                }
                else if (_Top > 0)
                {
                    float2 q = i.ws.xz * 0.32, q2 = mul(float2x2(0.8, -0.6, 0.6, 0.8), i.ws.xz) * 0.19 + 0.4;
                    float pick = smoothstep(0.40, 0.60, RowNoise(i.ws * 0.45 + 9));
                    float4 g = lerp(SAMPLE_TEXTURE2D(_TopMap, sampler_BaseMap, q), SAMPLE_TEXTURE2D(_TopMap, sampler_BaseMap, q2), pick);
                    float3 gb = Bump(TEXTURE2D_ARGS(_TopBump, sampler_BaseMap), q);
                    // Blend by height: soil fills cracks first and sharp edges stay bare.
                    float cover = saturate((n.y - lerp(1.0, 0.52, _Top) + (broad - 0.5) * 0.35 - (height - 0.5) * 0.45 + (crease - 0.5) * 0.16) * 5);
                    // Meadow colours drift between lush, dry and mossy over tens of metres.
                    float3 turf = g.rgb * lerp(float3(0.80, 0.92, 0.86), float3(1.42, 1.18, 0.98), smoothstep(0.25, 0.75, RowNoise(i.ws * 0.043 + 3) * 0.65 + broad * 0.35));
                    if (_Land > 0.5)
                    {
                        // Beyond the planted trees, wooded slopes: dark crowns with lighter gaps, thinning out with height.
                        float crowns = RowNoise(i.ws * 0.24) * 0.6 + RowNoise(i.ws * 0.61) * 0.4, stand = smoothstep(0.30, 0.55, RowFbm(i.ws * 0.012 + 5, 3) - i.ws.y * 0.0022 + 0.12);
                        turf = lerp(turf, float3(0.052, 0.078, 0.042) * lerp(0.55, 1.75, crowns), stand * smoothstep(105, 190, far));
                    }
                    albedo = lerp(albedo, turf, cover); height = lerp(height, g.a, cover); smooth = lerp(smooth, 0.08, cover);
                    bumped = normalize(lerp(bumped, normalize(n + float3(gb.x, 0, gb.y) * 0.8), cover)); flat = lerp(flat, length(gb), cover);
                }
                if (_Shore > 0)
                {
                    float2 q = i.ws.xz * 0.42; float4 g = SAMPLE_TEXTURE2D(_ShoreMap, sampler_BaseMap, q); float3 gb = Bump(TEXTURE2D_ARGS(_ShoreBump, sampler_BaseMap), q);
                    // In layers the gravel ends sharply: on this flat bank a soft end leaves half-seen pebbles in the grass.
                    float k = saturate(layers ? (0.40 + (broad - 0.5) * 0.4 + (g.a - 0.5) * 0.30 - i.ws.y) * 9 : (0.50 + (broad - 0.5) * 1.1 + (g.a - 0.5) * 0.45 - i.ws.y) * 3.2) * _Shore * saturate(n.y * 2 - 0.5);
                    if (layers) k = max(k, saturate(1.5 - (i.ws.y - ROW_WATER_Y) * 8) * _Shore * saturate(n.y * 2 - 0.5)); // never mud at the waterline
                    albedo = lerp(albedo, g.rgb * 0.95, k); height = lerp(height, g.a, k);
                    bumped = normalize(lerp(bumped, normalize(n + float3(gb.x, 0, gb.y)), k)); flat = lerp(flat, length(gb), k);
                }
                n = bumped;
                // Everything is dark and shiny where the river has wetted it.
                float wet = saturate(1 - (i.ws.y - ROW_WATER_Y - 0.10 - broad * 0.16) * 7) * _Shore;
                albedo *= lerp(1, 0.45, wet); smooth = lerp(smooth, 0.72, wet) * lerp(0.7, 1.15, height);
                // Bumps too small to see spread the shine out instead of sparkling.
                float rough = 1 - smooth; smooth = 1 - saturate(sqrt(rough * rough + saturate(1 - flat) * 1.1));
                RowSurface s; s.albedo = albedo * lerp(0.35, 1, i.c.r); s.normal = n; s.smoothness = smooth;
                s.occlusion = lerp(0.55, 1, saturate(height * 1.6)) * i.c.r; s.translucency = 0;
                float3 c = RowLight(s, i.ws, GetNormalizedScreenSpaceUV(i.cs));
                if (_Coat > 0)
                {
                    // Varnish: a smooth clear layer with its own sharp highlight over the wood grain.
                    float3 view = GetWorldSpaceNormalizeViewDir(i.ws), gloss = normalize(lerp(skin, n, 0.25));
                    float clear = (0.04 + 0.96 * pow(1 - saturate(dot(gloss, view)), 5)) * _Coat;
                    float glint = pow(saturate(dot(gloss, SafeNormalize(_RowSun.xyz + view))), 420) * 9 * MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws));
                    c = c * (1 - clear) + clear * (RowMirror(reflect(-view, gloss)) * 0.7 * s.occlusion );
                    c += _RowSunColor.rgb * min(clear * glint, 0.12); // varnish glints, but never burns out to flat white
                }
                return half4(RowMirrorFog(c, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment Empty
            float3 _LightDirection;
            float4 ShadowVert(A i) : SV_POSITION
            { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(RowSway(TransformObjectToWorld(i.p.xyz), i.c.g * _Wind), TransformObjectToWorldNormal(i.n), _LightDirection))); }
            half4 Empty() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment D
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            half4 D(V i) : SV_Target { LODFadeCrossFade(i.cs); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DN
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            half4 DN(V i) : SV_Target { LODFadeCrossFade(i.cs); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
        Pass
        {
            // Lets motion blur know the boat moves with the camera, so only the scenery streaks.
            Name "MotionVectors" Tags { "LightMode" = "MotionVectors" } ColorMask RG
            HLSLPROGRAM
            #pragma vertex MoveVert
            #pragma fragment Move
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct Moved { float4 cs : SV_POSITION; float4 now : TEXCOORD0; float4 before : TEXCOORD1; };
            Moved MoveVert(float4 p : POSITION)
            {
                Moved o; float4 ws = mul(UNITY_MATRIX_M, float4(p.xyz, 1)); o.cs = mul(UNITY_MATRIX_VP, ws);
                o.now = mul(_NonJitteredViewProjMatrix, ws); o.before = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, float4(p.xyz, 1))); return o;
            }
            float4 Move(Moved i) : SV_Target { return float4(CalcNdcMotionVectorFromCsPositions(i.now, i.before), 0, 0); }
            ENDHLSL
        }
    }
}
