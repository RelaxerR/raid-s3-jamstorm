Shader "SecondCatch/Boat Wake"
{
    Properties { _Foam ("Foam opacity", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Foam;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float wing = abs(input.uv.x * 2 - 1);
                float crest = input.uv.y - (0.25 + wing * 0.48);
                float foam = 1 - smoothstep(0.015, 0.12, abs(crest));
                foam *= smoothstep(0.15, 0.42, wing) * (1 - smoothstep(0.78, 1, wing));
                return half4(0.74, 0.91, 0.96, foam * _Foam * 0.8);
            }
            ENDHLSL
        }
    }
}
