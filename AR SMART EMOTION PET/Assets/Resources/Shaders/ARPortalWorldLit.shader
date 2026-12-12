Shader "Custom/ARPortalWorldLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.14
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Compare", Float) = 3
        [Enum(UnityEngine.Rendering.CullMode)] _CullMode ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+2"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "PortalWorldForward"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull [_CullMode]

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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                half _RimStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = texSample.rgb * _BaseColor.rgb;

                half3 n = normalize(IN.normalWS);
                half3 v = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                half ndl = saturate(dot(n, normalize(mainLight.direction)));
                half wrapDiffuse = saturate(dot(n, normalize(mainLight.direction)) * 0.5h + 0.5h);

                // Hemisphere ambient ấm áp ngoài trời rừng cổ tích
                half hemi = n.y * 0.5h + 0.5h;
                half3 skyAmbient = half3(0.56h, 0.78h, 0.96h);
                half3 groundAmbient = half3(0.28h, 0.36h, 0.24h);
                half3 ambient = lerp(groundAmbient, skyAmbient, hemi) * 0.52h;

                half3 direct = mainLight.color * lerp(ndl, wrapDiffuse, 0.35h) * 0.88h;

                half fresnel = pow(1.0h - saturate(dot(n, v)), 3.0h);
                half3 rim = half3(0.75h, 0.92h, 1.0h) * fresnel * _RimStrength;

                half3 color = albedo * (ambient + direct) + _EmissionColor.rgb + rim;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
