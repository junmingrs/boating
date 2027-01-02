Shader "Rowing/Translucent Finish Checkers"
{
    Properties
    {
        _Light ("Light Squares", Color) = (0.95, 0.93, 0.84, 1)
        _Dark ("Dark Squares", Color) = (0.04, 0.06, 0.06, 1)
        _Opacity ("Fabric Opacity", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Light, _Dark;
                half _Opacity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half checker = fmod(floor(input.uv.x) + floor(input.uv.y), 2.0);
                half4 color = lerp(_Light, _Dark, checker);
                color.a *= _Opacity;
                return color;
            }
            ENDHLSL
        }
    }
}
