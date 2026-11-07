Shader "MissionMoon/Saucer Warp Light"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (0.65, 0.9, 1.5, 1)
        _Flare ("Star shape", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Flare;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                float r2 = dot(p, p);
                float cross = pow(saturate(1 - abs(p.x) * 30), 2) * pow(saturate(1 - abs(p.y)), 3)
                    + pow(saturate(1 - abs(p.y) * 30), 2) * pow(saturate(1 - abs(p.x)), 3);
                float star = exp(-r2 * 65) * 4 + exp(-r2 * 8) * .3 + cross * 1.5;
                float trail = pow(saturate(1 - abs(p.y)), 3) * pow(saturate(1 - abs(p.x)), .25);
                return half4(_BaseColor.rgb * lerp(trail, star, _Flare), _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
