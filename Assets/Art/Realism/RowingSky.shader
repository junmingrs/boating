Shader "Rowing/Realistic Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "RowingCommon.hlsl"
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d), c;
                if (_RowSkyTurn.z > 0.5)
                {
                    c = RowPhoto(float3(d.x, max(d.y, 0.002), d.z), 0);
                    if (_PlanarPass.x > 0.5) c = lerp(min(c, 5), RowMirrorFog(min(c, 5), GetCameraPositionWS() + d * 800), exp(-max(d.y, 0) * 9) * 0.75);
                    return half4(c, 1);
                }
                c = RowSky(d); float s = saturate(dot(d, _RowSun.xyz));
                if (d.y > 0.01)
                {
                    float3 q = float3(d.xz / (d.y + 0.16) * 1.5, _Time.y * 0.004); q.x += _Time.y * 0.006;
                    float n = RowFbm(q * float3(1, 1.9, 1), 6);
                    float cover = smoothstep(0.47, 0.72, n) * smoothstep(0.01, 0.16, d.y);
                    float lit = saturate((n - RowFbm(q * float3(1, 1.9, 1) + float3(_RowSun.xz * 0.22, 0), 4)) * 3.5 + 0.55);
                    float3 cloud = lerp(_RowHorizon.rgb * 0.62 + _RowZenith.rgb * 0.3, _RowHorizon.rgb * 1.05 + _RowGlow.rgb * (0.16 + pow(s, 6.0) * 0.9), lit);
                    c = lerp(c, cloud, cover * 0.88);
                }
                c += _RowSunColor.rgb * smoothstep(0.99985, 0.99994, s) * 14 + _RowSunColor.rgb * pow(s, 900) * 0.8;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
