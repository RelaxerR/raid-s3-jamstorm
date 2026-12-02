Shader "Second Catch/Voyage Sky"
{
    Properties
    {
        [NoScaleOffset] _DaySky ("Day panorama", 2D) = "white" {}
        [NoScaleOffset] _NightSky ("Night panorama", 2D) = "black" {}
        _Blend ("Night blend", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_DaySky);
            SAMPLER(sampler_DaySky);
            TEXTURE2D(_NightSky);
            SAMPLER(sampler_NightSky);
            CBUFFER_START(UnityPerMaterial)
                float _Blend;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.direction = positionOS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float2 uv = float2(0.5 - atan2(d.z, d.x) / TWO_PI, 0.5 + asin(clamp(d.y, -1.0, 1.0)) / PI);
                half3 day = SAMPLE_TEXTURE2D(_DaySky, sampler_DaySky, uv).rgb;
                half3 night = SAMPLE_TEXTURE2D(_NightSky, sampler_NightSky, uv).rgb;
                return half4(lerp(day, night, _Blend), 1.0);
            }
            ENDHLSL
        }
    }
}
