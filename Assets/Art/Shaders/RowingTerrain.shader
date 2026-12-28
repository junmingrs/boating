Shader "Rowing/Layered Terrain"
{
    Properties
    {
        _BaseMap ("Ground Detail", 2D) = "white" {}
        _LowColor ("Low and Wet Tint", Color) = (0.72, 0.84, 0.75, 1)
        _HighColor ("Dry Tint", Color) = (1.05, 1.08, 0.92, 1)
        _BlendHeight ("Blend Height", Float) = 0.15
        _BlendWidth ("Blend Width", Float) = 0.35
        _TextureScale ("Detail Scale", Float) = 0.14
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
                half4 _LowColor, _HighColor;
                float _BlendHeight, _BlendWidth, _TextureScale;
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
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p), t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), t.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1.0), t.x), t.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 ground = input.world.xz;
                float broad = Noise(ground * .038);
                float patches = Noise(ground * .13 + 17.0);
                float pattern = broad * .67 + patches * .33;
                float wetness = smoothstep(_BlendHeight - _BlendWidth,
                    _BlendHeight + _BlendWidth,
                    input.world.y + (pattern - .5) * .24);
                float2 uv = (ground + float2(
                    sin(ground.y * .085) * .55, sin(ground.x * .072) * .55))
                    * _TextureScale;
                half3 detail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 color = detail * lerp(_LowColor.rgb, _HighColor.rgb, wetness);
                color *= .75 + .48 * pattern;
                Light sun = GetMainLight();
                color *= .78 + .22 * saturate(dot(normalize(input.normal), sun.direction));
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
