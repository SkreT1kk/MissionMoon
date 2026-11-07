Shader "MissionMoon/Mine Methane"
{
    Properties { _BaseColor("Methane", Color) = (.1,.62,.67,1) _LakeRadius("Lake radius",Float)=4.5 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _LakeRadius;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 local:TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 p=i.positionOS.xyz;
                p.y += sin(p.x*2.5+_Time.y)*cos(p.z*2-_Time.y*.7)*.022;
                o.world=TransformObjectToWorld(p);
                o.local=p;
                o.positionCS=TransformWorldToHClip(o.world);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float wave=sin(i.local.x*3+sin(i.local.z*2+_Time.y)*.8+_Time.y*.6);
                float rings=sin(length(i.local.xz-float2(1,-1))*6-_Time.y*1.6);
                float edge=smoothstep(_LakeRadius*.84,_LakeRadius,length(i.local.xz));
                float sheen=pow(saturate(wave),16)*.17+pow(saturate(rings),24)*.10;
                half3 color=_BaseColor.rgb*(.7+.13*wave)+half3(.22,.6,.58)*(sheen+edge*.23);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
