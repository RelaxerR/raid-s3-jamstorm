Shader "OceanPro/Depth Foam Water"
{
    Properties
    {
        _ShallowColor ("Shallow Water", Color) = (0.04, 0.44, 0.60, 1)
        _DeepColor ("Deep Water", Color) = (0.005, 0.035, 0.12, 1)
        _FoamColor ("Foam", Color) = (0.82, 0.94, 1, 1)
        _WaveHeight ("Wave Height", Float) = 1.8
        _WaveSpeed ("Wave Speed", Float) = 1
        _Steepness ("Wave Steepness", Float) = 0.62
        _DepthDensity ("Depth Darkening", Float) = 0.045
        _Opacity ("Water Opacity", Range(0.1, 1)) = 0.82
        _FresnelStrength ("Fresnel Highlight", Range(0, 1)) = 0.3
        _FoamDepth ("Intersection Foam Depth", Float) = 0.7
        _CrestFoamStrength ("Crest Foam", Range(0, 2)) = 0.8
        _IntersectionFoamStrength ("Object/shore Foam", Range(0, 2)) = 1.1
        _FoamScale ("Foam Pattern Scale", Float) = 0.12
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _ShallowColor;
            fixed4 _DeepColor;
            fixed4 _FoamColor;
            float3 _FieldCenter;
            float _WaveHeight;
            float _WaveSpeed;
            float _WaveTime;
            float _Steepness;
            float _DepthDensity;
            float _Opacity;
            float _FresnelStrength;
            float _FoamDepth;
            float _CrestFoamStrength;
            float _IntersectionFoamStrength;
            float _FoamScale;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float4 screenPosition : TEXCOORD0;
                float3 worldPosition : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
                float waveDisplacement : TEXCOORD4;
                float3 baseWorldPosition : TEXCOORD5;
            };

            #include "OceanSurface.hlsl"

            v2f vert(appdata v)
            {
                v2f o;
                float3 basePosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 p = SampleSurface(basePosition);
                float3 tangentX = SampleSurface(basePosition + float3(0.02, 0, 0)) - p;
                float3 tangentZ = SampleSurface(basePosition + float3(0, 0, 0.02)) - p;

                float3 viewPosition = mul(UNITY_MATRIX_V, float4(p, 1)).xyz;
                o.position = mul(UNITY_MATRIX_P, float4(viewPosition, 1));
                o.screenPosition = ComputeScreenPos(o.position);
                o.worldPosition = p;
                o.worldNormal = normalize(cross(tangentZ, tangentX));
                o.baseWorldPosition = basePosition;
                o.eyeDepth = -viewPosition.z;
                o.waveDisplacement = p.y - basePosition.y;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPosition));
                float sceneEyeDepth = LinearEyeDepth(rawDepth);
                float thickness = max(0.0, sceneEyeDepth - i.eyeDepth);
                float depthFactor = 1.0 - exp(-thickness * _DepthDensity);
                float3 waterColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(depthFactor));

                float3 N = normalize(i.worldNormal);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPosition);
                float fresnel = pow(1.0 - saturate(abs(dot(N, V))), 3.0) * _FresnelStrength;
                waterColor = lerp(waterColor, _ShallowColor.rgb * 0.45 + 0.25, fresnel);

                float2 radialDelta = i.baseWorldPosition.xz - _FieldCenter.xz;
                float radialDistance = sqrt(dot(radialDelta, radialDelta) + 0.25);
                float2 foamUV = float2(radialDistance, atan2(radialDelta.y, radialDelta.x)) * max(_FoamScale, 0.001);
                float n1 = sin(dot(foamUV, float2(1.7, 2.3)) + _Time.y * 0.22);
                float n2 = sin(dot(foamUV, float2(-2.1, 1.4)) - _Time.y * 0.17);
                float n3 = sin(dot(foamUV, float2(4.2, 3.1)) + _Time.y * 0.31);
                float foamNoise = saturate(0.5 + 0.25 * n1 + 0.18 * n2 + 0.12 * n3);
                float crest = saturate((i.waveDisplacement / max(_WaveHeight * AmplitudeScale(i.baseWorldPosition.xz), 0.001) - 0.34) * 3.0);
                float crestFoam = smoothstep(0.48, 0.78, crest) * _CrestFoamStrength;
                float intersection = 1.0 - smoothstep(0.0, max(_FoamDepth, 0.001), thickness);
                float wakeFoam = OceanWakeFoam(i.worldPosition.xz);
                float foamMask = max(max(crestFoam, intersection * _IntersectionFoamStrength), wakeFoam);
                float brokenFoam = smoothstep(0.30, 0.72, foamMask * foamNoise);

                waterColor = lerp(waterColor, _FoamColor.rgb, saturate(brokenFoam));
                float alpha = saturate(_Opacity * (0.66 + 0.34 * depthFactor) + brokenFoam * 0.16);
                return fixed4(waterColor, alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
