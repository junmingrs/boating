Shader "Rowing/Stylized River"
{
    Properties
    {
        _DeepColor ("Deep Water", Color) = (0.05, 0.34, 0.78, 1)
        _ShallowColor ("Shallows", Color) = (0.12, 0.64, 0.82, 1)
        _FoamColor ("Shore Foam", Color) = (0.75, 0.96, 0.96, 1)
        _FlowSpeed ("Flow Speed", Range(0, 2)) = 0.35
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float across = saturate(input.uv.x);
                float shore = min(across, 1.0 - across);
                float flow = input.uv.y - _Time.y * _FlowSpeed;

                // Alternating fine highlights stay subtle in the centre of the channel.
                float ripple = sin(flow * 0.95 + across * 16.0)
                    * sin(flow * 0.57 - across * 11.0);
                float shallows = 1.0 - smoothstep(0.03, 0.32, shore);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallows * 0.70);
                water += ripple * 0.008;

                // Wavy foam is confined to the edges; no added obstacle colliders.
                float wave = sin(flow * 3.8 + sin(flow * 0.9) * 1.7) * 0.013;
                float edge = shore + wave;
                float foam = 1.0 - smoothstep(0.025, 0.075, edge);
                foam *= 0.78 + 0.22 * sin(flow * 5.2 + across * 17.0);
                return half4(lerp(water, _FoamColor.rgb, saturate(foam)), 1);
            }
            ENDHLSL
        }
    }
}
