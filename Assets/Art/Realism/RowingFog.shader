Shader "Hidden/Rowing/Height Fog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off Blend One SrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "RowingCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                float depth = SampleSceneDepth(i.texcoord);
                // Smoothed edges mix near and far; use the near depth beside held things or they get a pale outline.
                float2 px = 1.0 / _ScaledScreenParams.xy; float close = LinearEyeDepth(depth, _ZBufferParams), nearest = close;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float d = SampleSceneDepth(i.texcoord + px * float2(k < 2 ? k * 2 - 1 : 0, k < 2 ? 0 : k * 2 - 5));
                    float e = LinearEyeDepth(d, _ZBufferParams); nearest = min(nearest, e); if (e < close && e < 6) { close = e; depth = d; }
                }
                float3 ws = ComputeWorldSpacePosition(i.texcoord, depth, UNITY_MATRIX_I_VP);
                // Water is drawn later and brings its own fog. Edges of things in front of it still need theirs.
                if (depth > 0 && GetCameraPositionWS().y > ROW_WATER_Y && ws.y < ROW_WATER_Y - 0.25 && nearest > close * 0.9) return half4(0, 0, 0, 1);
                float4 f = RowFog(ws, i.positionCS.xy, 24);
                #if UNITY_REVERSED_Z
                bool sky = depth <= 0.0;
                #else
                bool sky = depth >= 1.0;
                #endif
                // The sky already contains its own haze, so fog only veils it near the horizon.
                if (sky && _RowFog.w > 0)
                {
                    float up = normalize(ws - GetCameraPositionWS()).y; float k = exp(-max(up, 0) * 9);
                    f = lerp(float4(0, 0, 0, 1), f, k * 0.75);
                }
                return f;
            }
            ENDHLSL
        }
    }
}
