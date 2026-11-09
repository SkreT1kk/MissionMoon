Shader "MissionMoon/Menu Space"
{
    Properties
    {
        [KeywordEnum(Backdrop, Planet, Meteor)] _Effect ("Effect", Float) = 0
        _EarthMap ("Blue Marble map", 2D) = "black" {}
        _Longitude ("Earth longitude", Range(0, 1)) = 0.52
        [HDR] _MeteorColor ("Meteor color", Color) = (0.38, 0.63, 1, 1)
        [Toggle] _WriteDepth ("Write depth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite [_WriteDepth]
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma shader_feature_local_fragment _EFFECT_BACKDROP _EFFECT_PLANET _EFFECT_METEOR

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Effect;
                float _Longitude;
                float4 _MeteorColor;
                float _WriteDepth;
            CBUFFER_END

            TEXTURE2D(_EarthMap);
            SAMPLER(sampler_EarthMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.11369));
                p += dot(p, p.yx + 19.19);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), t.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), t.x), t.y);
            }

            float Cloud(float2 p)
            {
                return 0.54 * Noise(p) + 0.26 * Noise(p * 2.05 + 13)
                     + 0.13 * Noise(p * 4.16 + 3) + 0.07 * Noise(p * 8.19 - 9);
            }

            float3 Backdrop(float2 uv)
            {
                float2 p = (uv - 0.5) * float2(2.35, 1.26);
                float2 cloudUv = float2(0.88 * p.x + 0.47 * p.y, p.y - 0.50 * p.x);
                float detail = Cloud(cloudUv * float2(6, 13) + float2(9.7, 5.3));
                float lane = cloudUv.y - 0.13 - 0.11 * Noise(float2(p.x * 4 + 2, 8));
                float mist = exp(-5.5 * lane * lane) * smoothstep(-1.08, 0.48, p.x);
                float threads = exp(-42 * lane * lane) * smoothstep(0.27, 0.77, detail);
                float3 blue = float3(0.010, 0.026, 0.047);
                float3 violet = float3(0.025, 0.014, 0.048);
                float3 sky = float3(0.0027, 0.0055, 0.0130);
                sky += mist * (0.22 + 0.57 * detail) * lerp(blue, violet, Noise(cloudUv * 3 + 18));
                sky += mist * threads * float3(0.010, 0.016, 0.033);

                float2 grid = uv * float2(277, 154);
                float2 cell = floor(grid);
                float seed = Hash(cell);
                float2 center = float2(Hash(cell + 5), Hash(cell + 27)) * 0.62 + 0.19;
                float starShape = 1 - smoothstep(0.02, 0.17, length(frac(grid) - center));
                float brightness = pow(saturate((seed - 0.958) / 0.042), 2);
                float3 star = lerp(float3(0.19, 0.33, 0.57), float3(0.72, 0.49, 0.30), Hash(cell + 32));
                return sky + starShape * brightness * star;
            }

            float4 Earth(float2 uv)
            {
                float2 p = (uv - 0.5) / 0.345;
                float radius = length(p);
                float edge = max(fwidth(radius), 0.002);
                float disk = 1 - smoothstep(1 - edge, 1 + edge, radius);
                float depth = sqrt(saturate(1 - dot(p, p)));
                float3 normal = normalize(float3(p, depth) + float3(0, 0, 0.0001));

                // Blue Marble courtesy of NASA/GSFC and NASA's Earth Observatory.
                float3 surface = normal;
                surface.xy = mul(float2x2(0.9816, 0.1908, -0.1908, 0.9816), surface.xy);
                surface.yz = mul(float2x2(0.9659, 0.2588, -0.2588, 0.9659), surface.yz);
                float longitude = frac(atan2(surface.x, surface.z) * 0.159154943 + _Longitude + _Time.y * 0.0012);
                float latitude = asin(clamp(surface.y, -1, 1)) * 0.318309886 + 0.5;
                float3 albedo = SAMPLE_TEXTURE2D(_EarthMap, sampler_EarthMap, float2(longitude, latitude)).rgb;

                float3 sun = normalize(float3(-0.61, 0.67, 0.54));
                float daylight = saturate(dot(normal, sun));
                float dayEdge = saturate(dot(normalize(float3(p, 0) + float3(0, 0, 0.0001)), sun) * 1.7 + 0.20);
                float rim = pow(saturate(1 - depth), 2.6) * (0.06 + 0.94 * dayEdge);
                float3 surfaceColor = albedo * (0.034 + 1.08 * daylight) * float3(0.78, 0.94, 1.10);
                surfaceColor += float3(0.025, 0.22, 0.60) * rim * 0.52;

                float atmosphere = exp(-max(0, radius - 1) * 28) * (0.10 + 0.67 * dayEdge);
                atmosphere *= 1 - smoothstep(1.13, 1.35, radius);
                return float4(lerp(float3(0.065, 0.28, 0.68), surfaceColor, disk),
                              saturate(disk + (1 - disk) * atmosphere));
            }

            float4 Meteor(float2 uv)
            {
                float x = uv.x;
                float y = abs(uv.y - 0.5);
                const float headX = 0.88;
                float trail = saturate(x / headX);
                float taper = lerp(0.10, 0.019, trail);
                float cutoff = 1 - smoothstep(headX, headX + 0.07, x);
                float glow = pow(trail, 2.3) * exp(-y * y / max(0.001, taper * taper)) * cutoff;
                float2 headUV = float2((x - headX) * 25, y * 5.2);
                float head = exp(-dot(headUV, headUV) * 3.0);
                float halo = exp(-dot(headUV, headUV) * 0.9) * 0.21;
                return float4(lerp(_MeteorColor.rgb, float3(1.45, 1.55, 1.75), head * 0.78),
                              saturate(0.55 * glow + 0.79 * head + halo));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(_EFFECT_PLANET)
                    return Earth(input.uv);
                #elif defined(_EFFECT_METEOR)
                    return Meteor(input.uv);
                #else
                    return float4(Backdrop(input.uv), 1);
                #endif
            }
            ENDHLSL
        }
    }
}
