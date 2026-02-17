Shader "Suburbia/VoxelGlass"
{
    Properties
    {
        _BaseAlpha ("Base Alpha", Range(0, 1)) = 0.42
        _TintStrength ("Tint Strength", Range(0, 1)) = 0.78
        _TintColor ("Tint Color", Color) = (0.62, 0.78, 0.95, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.96
        _SpecularStrength ("Specular Strength", Range(0, 3)) = 1.55
        _ReflectionStrength ("Reflection Strength", Range(0, 3)) = 1.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalRenderPipeline"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half _BaseAlpha;
            half _TintStrength;
            half4 _TintColor;
            half _Smoothness;
            half _SpecularStrength;
            half _ReflectionStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 viewDirWS : TEXCOORD2;
                half4 color : COLOR;
                half opacity : TEXCOORD3;
                half fogCoord : TEXCOORD4;
                float4 shadowCoord : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);

                output.positionHCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = NormalizeNormalPerVertex(normalInputs.normalWS);
                output.viewDirWS = GetWorldSpaceViewDir(positionInputs.positionWS);
                output.color = input.color;
                output.opacity = saturate(input.uv.x);
                output.fogCoord = ComputeFogFactor(positionInputs.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(positionInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                half3 viewDirWS = SafeNormalize(input.viewDirWS);
                half3 base = lerp(input.color.rgb, _TintColor.rgb, _TintStrength);

                Light mainLight = GetMainLight(input.shadowCoord);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half shadowedNdl = ndl * mainLight.distanceAttenuation * mainLight.shadowAttenuation;

                half3 diffuse = base * mainLight.color * shadowedNdl * 0.25h;
                half3 ambient = SampleSH(normalWS) * base * 0.55h;

                half3 halfDir = SafeNormalize(mainLight.direction + viewDirWS);
                half ndh = saturate(dot(normalWS, halfDir));
                half spec = pow(ndh, lerp(24.0h, 96.0h, _Smoothness)) * _SpecularStrength * shadowedNdl;

                half3 reflectDir = reflect(-viewDirWS, normalWS);
                half roughness = saturate(1.0h - _Smoothness);
                half3 env = GlossyEnvironmentReflection(reflectDir, roughness, 1.0h) * _ReflectionStrength;

                half ndv = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - ndv, 4.0h);
                half3 color = ambient + diffuse + (spec * mainLight.color) + (env * (0.4h + 0.6h * fresnel));

                color = MixFog(color, input.fogCoord);
                half alpha = saturate(_BaseAlpha * input.opacity);
                return half4(saturate(color), alpha);
            }
            ENDHLSL
        }
    }
}
