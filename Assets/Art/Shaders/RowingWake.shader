Shader "Rowing/Soft Wake"
{
    Properties
    {
        _Color ("Wake Color", Color) = (0.54, 0.72, 0.68, 0.34)
        _WakeStrength ("Wake Strength", Range(0, 1)) = 1
        _SoftEdges ("Feather Trail Edges", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _WakeStrength;
                half _SoftEdges;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color * _Color;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half edge = smoothstep(0.0, 0.45, input.uv.y) *
                    (1.0 - smoothstep(0.55, 1.0, input.uv.y));
                half broken = smoothstep(0.2, 0.72,
                    0.54 + 0.23 * sin(input.uv.x * 37.0 + _Time.y * 1.4)
                    + 0.20 * sin(input.uv.x * 67.0 + input.uv.y * 8.0));
                half4 color = input.color;
                color.a *= _WakeStrength * lerp(1.0, edge * broken, _SoftEdges);
                return color;
            }
            ENDHLSL
        }
    }
}
