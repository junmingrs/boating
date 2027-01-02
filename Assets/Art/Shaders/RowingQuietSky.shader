Shader "Rowing/Quiet Sky"
{
    Properties
    {
        _Zenith ("Upper Sky", Color) = (0.34, 0.50, 0.66, 1)
        _Horizon ("Horizon Haze", Color) = (0.66, 0.75, 0.74, 1)
        _Below ("Below Horizon", Color) = (0.54, 0.64, 0.63, 1)
        _Cloud ("Soft Cloud", Color) = (0.88, 0.89, 0.85, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            half4 _Zenith, _Horizon, _Below, _Cloud;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 clip : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityObjectToClipPos(input.positionOS);
                output.clip = output.positionCS;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 ndc = input.clip.xy / input.clip.w;
                float3 cameraRay = normalize(float3(
                    ndc.x / UNITY_MATRIX_P._m00,
                    ndc.y / UNITY_MATRIX_P._m11, -1.0));
                float3 direction = normalize(mul((float3x3)unity_CameraToWorld, cameraRay));
                float height = direction.y;
                half3 sky = lerp(_Below.rgb, _Horizon.rgb, smoothstep(-0.18, 0.03, height));
                sky = lerp(sky, _Zenith.rgb, smoothstep(-0.03, 0.75, height));
                float3 compass = normalize(float3(direction.x, 0, direction.z));
                float ridge = 0.02 + 0.021 * sin(compass.x * 12.0 + compass.z * 5.0) +
                    0.014 * sin(compass.x * 27.0 - compass.z * 19.0);
                float silhouette = 1.0 - smoothstep(ridge - 0.015, ridge + 0.022, height);
                half3 distantLand = lerp(half3(0.45, 0.56, 0.54),
                    _Horizon.rgb, smoothstep(-0.10, ridge + 0.04, height));
                sky = lerp(sky, distantLand, silhouette * 0.72);
                // Broad, low-contrast cloud patches; no texture fetches or moving geometry.
                float2 p = direction.xz / max(0.22, height + 0.35);
                float cloud = sin(p.x * 4.3 + sin(p.y * 2.6) * 0.8) *
                    sin(p.y * 3.7 - p.x * 0.8);
                cloud += sin(p.x * 7.1 - p.y * 4.3) * 0.27;
                float coverage = smoothstep(0.32, 0.85, cloud) *
                    smoothstep(0.08, 0.27, height) * (1.0 - smoothstep(0.58, 0.85, height));
                sky = lerp(sky, _Cloud.rgb, coverage * 0.17);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
