Shader "SecondCatch/School Ripples"
{
    Properties
    {
        _Tint ("Water disturbance", Color) = (0.50, 0.85, 0.94, 1)
        _Phase ("School phase", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Phase;
            CBUFFER_END

            struct Input { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Input input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half Ripple(float2 p, float age)
            {
                float radius = length(p);
                float edge = abs(radius - lerp(0.045, 0.20, age));
                float width = max(fwidth(radius), 0.008);
                half intensity = 1 - smoothstep(0.009, 0.009 + width, edge);
                // Short irregular glints keep the disturbance on the water from looking like a target.
                half arc = smoothstep(-0.72, 0.12, sin(atan2(p.y, p.x) * 3 + age * 4));
                return intensity * arc * smoothstep(0, 0.16, age) * (1 - smoothstep(0.65, 1, age));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * 0.53 + _Phase;
                half foam = max(Ripple(input.uv - float2(0.23, 0.45), frac(t)),
                            max(Ripple(input.uv - float2(0.54, 0.66), frac(t + 0.38)),
                                Ripple(input.uv - float2(0.75, 0.36), frac(t + 0.73))));
                return half4(MixFog(_Tint.rgb, input.fog), foam * 0.86);
            }
            ENDHLSL
        }
    }
}
