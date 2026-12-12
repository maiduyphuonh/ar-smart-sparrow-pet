Shader "Custom/ARPortalSkyDome"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.20, 0.55, 0.92, 1)
        _HorizonColor ("Horizon Color", Color) = (0.72, 0.91, 0.99, 1)
        _GroundColor ("Ground Haze Color", Color) = (0.45, 0.72, 0.46, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.76, 1)
        _SunDir ("Sun Direction", Vector) = (0.35, 0.48, -0.78, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Compare", Float) = 3
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+3"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "PortalSkyForward"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite Off
            ZTest LEqual
            Cull Front

            Stencil
            {
                Ref 1
                Comp [_StencilComp]
                Pass Keep
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDir;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dirOS       : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = normalize(IN.positionOS.xyz);
                return OUT;
            }

            half hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = hash21(i);
                half b = hash21(i + float2(1.0, 0.0));
                half c = hash21(i + float2(0.0, 1.0));
                half d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                half y = (half)d.y;

                half3 sky = y >= 0.0h
                    ? lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(y), 0.65h))
                    : lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-y * 3.0h));

                // Mây bồng bềnh trôi nhẹ trên vòm trời
                if (d.y > 0.03)
                {
                    float2 cloudUV = d.xz / (d.y + 0.18) * 1.45 + float2(_Time.y * 0.025, _Time.y * 0.012);
                    half n1 = valueNoise(cloudUV);
                    half n2 = valueNoise(cloudUV * 2.3 + float2(4.1, 1.7));
                    half cloud = saturate((n1 * 0.65h + n2 * 0.35h - 0.56h) * 3.8h) * saturate((half)d.y * 4.0h);
                    sky = lerp(sky, half3(1.0h, 0.99h, 0.96h), cloud * 0.85h);
                }

                // Mặt trời + quầng sáng ấm
                float3 sunD = normalize(_SunDir.xyz);
                half sunDot = saturate((half)dot(d, sunD));
                half sunDisc = smoothstep(0.9965h, 0.9992h, sunDot);
                half sunGlow = pow(sunDot, 14.0h) * 0.45h;
                sky += _SunColor.rgb * (sunDisc * 1.2h + sunGlow);

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
