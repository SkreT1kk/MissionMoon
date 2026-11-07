Shader "MissionMoon/Oxygen Pocket"
{
    Properties { _BaseColor("Oxygen", Color) = (.3,.9,1,.28) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.world=TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.normal);
                float rim=pow(1-saturate(dot(n,normalize(_WorldSpaceCameraPos-i.world))),2.2);
                float glint=pow(saturate(dot(n,normalize(float3(-.5,.75,-.5)))),38);
                float ribbon=pow(saturate(sin(n.y*18+_Time.y*.7)),24)*rim*.12;
                return half4(_BaseColor.rgb+glint*.7+rim*.2,.035+rim*.52+glint*.6+ribbon);
            }
            ENDHLSL
        }
    }
}
