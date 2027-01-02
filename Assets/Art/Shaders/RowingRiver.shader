Shader "Rowing/Stylized River"
{
    Properties
    {
        _DeepColor ("Deep Water", Color) = (0.045, 0.18, 0.21, 1)
        _ShallowColor ("Shallows", Color) = (0.12, 0.26, 0.24, 1)
        _FoamColor ("Shore Glimmer", Color) = (0.30, 0.40, 0.36, 1)
        _FlowSpeed ("Flow Speed", Range(0, 2)) = 0.22
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "River"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                float _FlowSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float across = saturate(input.uv.x);
                float shore = min(across, 1.0 - across);
                float flow = input.uv.y - _Time.y * _FlowSpeed;
                // Large, slow eddies break the tiled look without bending the
                // water mesh or changing the collision-free river surface.
                float eddy = sin(input.world.x * .095 + input.world.z * .13 +
                    sin(input.world.z * .065 - _Time.y * .085) * .9);
                float drift = sin(input.world.x * .18 - input.world.z * .075 +
                    _Time.y * .055);
                float variation = eddy * .60 + drift * .40;
                float warp = sin(input.world.x * .25 + flow * .11) * .48 +
                    sin(input.world.z * .19 - flow * .09) * .35;
                float a = flow * .85 + input.world.x * .63 + warp;
                float b = input.world.x * 1.27 - flow * .55 + warp * .5;
                float c = input.world.z * .77 + input.world.x * .35 + _Time.y * .27;
                float ripple = sin(a) * sin(b) * .7 + sin(c) * .3;
                float shallows = 1.0 - smoothstep(0.015, 0.18, shore);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallows * .55);
                water *= 1.0 + variation * .16;
                water += ripple * .004;

                // Small, moving highlights read as reflected sky rather than
                // painted stripes; the water remains opaque for the minimap.
                float3 normal = normalize(float3(
                    -0.027 * cos(a) + 0.018 * cos(b) - 0.008 * cos(c),
                    1.0,
                    -0.024 * cos(a) + 0.014 * cos(b) - 0.008 * cos(c)));
                Light sun = GetMainLight();
                float3 view = normalize(_WorldSpaceCameraPos - input.world);
                float3 halfway = normalize(sun.direction + view);
                float glint = pow(saturate(dot(normal, halfway)), 85.0);
                float fresnel = pow(1.0 - saturate(dot(normal, view)), 3.0);
                water += sun.color * glint * .09 + float3(.085, .135, .14) * fresnel;
                float nearWater = saturate(1.0 -
                    distance(_WorldSpaceCameraPos, input.world) / 24.0);
                float micro = max(0.0, sin(input.world.x * 5.6 + flow * 5.1) *
                    sin(input.world.z * 4.7 - flow * 2.9 + _Time.y * .8));
                water += pow(micro, 5.0) * nearWater * .006;

                // Broken, narrow shore glints: no continuous white outline.
                float edge = shore + sin(flow * 1.7 + warp) * .003;
                float glimmer = 1.0 - smoothstep(.002, .018, edge);
                glimmer *= smoothstep(.48, .78,
                    sin(flow * 2.1 + input.world.x * .17) * .5 + .5);
                return half4(MixFog(lerp(water, _FoamColor.rgb, glimmer * .19),
                    input.fogFactor), 1);
            }
            ENDHLSL
        }
    }
}
