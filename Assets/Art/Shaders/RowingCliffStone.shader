Shader "Rowing/Weathered Cliff"
{
    Properties
    {
        _BaseMap ("Stone Detail", 2D) = "white" {}
        _StoneTint ("Stone Tint", Color) = (1.13, 1.16, 1.12, 1)
        _MossTint ("Moss Tint", Color) = (0.53, 0.66, 0.45, 1)
        _DetailScale ("Stone Scale", Float) = 0.16
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _StoneTint, _MossTint;
                float _DetailScale;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normal);
                float3 weights = pow(abs(n), 3.0);
                weights /= max(.001, weights.x + weights.y + weights.z);
                float3 p = input.world * _DetailScale;
                half3 stone =
                    SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy).rgb * weights.x +
                    SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz).rgb * weights.y +
                    SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy).rgb * weights.z;
                float bedding = sin(input.world.y * 2.9 +
                    sin(input.world.x * .16 + input.world.z * .11) * 1.4);
                float weather = sin(input.world.z * .13 - input.world.x * .09);
                stone *= _StoneTint.rgb * (.92 + .065 * bedding + .08 * weather);
                float moss = smoothstep(.28, .68, n.y) *
                    smoothstep(.22, .7, weather * .5 + .5) * .45;
                stone = lerp(stone, stone * _MossTint.rgb, moss);
                Light sun = GetMainLight();
                stone *= .82 + .18 * saturate(dot(n, sun.direction));
                return half4(MixFog(stone, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
