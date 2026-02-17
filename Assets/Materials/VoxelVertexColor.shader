Shader "Suburbia/VoxelVertexColor"
{
    Properties
    {
        _Smoothness ("Smoothness Scale", Range(0, 2)) = 1.1
        _Metallic ("Metallic", Range(0, 1)) = 0.05
        _SpecularStrength ("Specular Strength", Range(0, 4)) = 1.35
        _ReflectionStrength ("Reflection Strength", Range(0, 4)) = 1.25
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 0.95
        _MicroVariation ("Micro Variation", Range(0, 1)) = 0.35
        _NormalMicroFacet ("Normal Micro Facet", Range(0, 0.25)) = 0.075
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalRenderPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half _Smoothness;
            half _Metallic;
            half _SpecularStrength;
            half _ReflectionStrength;
            half _AmbientStrength;
            half _MicroVariation;
            half _NormalMicroFacet;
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
                half fogCoord : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
                half opacity : TEXCOORD5;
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

            half Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 baseColor = input.color.rgb;
                half glossMask = pow(saturate(input.color.a), 0.58h);
                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                half3 viewDirWS = SafeNormalize(input.viewDirWS);

                // Quantized world-space jitter gives broad voxel faces visible highlight breakup.
                half3 cell = floor(input.positionWS * 6.0h);
                half nx = (Hash31(cell + half3(11.3h, 0.7h, 5.9h)) * 2.0h) - 1.0h;
                half ny = (Hash31(cell + half3(3.4h, 17.2h, 1.6h)) * 2.0h) - 1.0h;
                half nz = (Hash31(cell + half3(8.1h, 2.2h, 14.5h)) * 2.0h) - 1.0h;
                half3 microNormal = SafeNormalize(half3(nx, ny, nz));
                half normalJitter = _NormalMicroFacet * (0.35h + (0.65h * glossMask));
                normalWS = SafeNormalize(normalWS + (microNormal * normalJitter));

                // Add subtle micro-variation so large merged faces do not feel perfectly dead-flat.
                half noise = Hash31(input.positionWS * 1.73h);
                half smoothness = saturate((lerp(0.18h, 1.0h, glossMask) + ((noise - 0.5h) * _MicroVariation * 0.42h)) * _Smoothness);
                half roughness = saturate(1.0h - smoothness);

                Light mainLight = GetMainLight(input.shadowCoord);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half shadowedNdl = ndl * mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half3 diffuse = baseColor * mainLight.color * shadowedNdl;

                half3 ambient = SampleSH(normalWS) * baseColor * _AmbientStrength;

                half3 halfDir = SafeNormalize(mainLight.direction + viewDirWS);
                half ndh = saturate(dot(normalWS, halfDir));
                half specPower = exp2(2.5h + (smoothness * 11.0h));
                half specLobe = pow(ndh, specPower);
                half broadSpec = pow(ndh, exp2(1.2h + (smoothness * 5.5h))) * 0.38h;
                half specFactor = (specLobe + broadSpec) * _SpecularStrength * shadowedNdl;

                half3 dielectricSpec = half3(0.045h, 0.045h, 0.045h);
                half3 specColor = lerp(dielectricSpec, baseColor, _Metallic);
                half3 specular = specColor * specFactor * mainLight.color;

                half3 reflectDir = reflect(-viewDirWS, normalWS);
                half3 envReflection = GlossyEnvironmentReflection(reflectDir, roughness, 1.0h);
                half ndv = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - ndv, 5.0h);
                half reflectionMask = lerp(0.28h, 1.0h, glossMask);
                half3 reflection = envReflection * specColor * _ReflectionStrength * reflectionMask * (0.38h + (0.62h * fresnel));

                half coat = pow(ndh, 48.0h) * (0.08h + (0.12h * glossMask)) * shadowedNdl;
                half3 clearCoat = mainLight.color * coat;

                // Small warm rim light for nostalgic highlights at grazing angles.
                half rim = pow(1.0h - ndv, 3.0h) * 0.12h;
                half3 rimColor = baseColor * half3(1.0h, 0.9h, 0.78h) * rim;

                half3 color = ambient + diffuse + specular + reflection + clearCoat + rimColor;
                color = MixFog(color, input.fogCoord);
                return half4(saturate(color), 1.0h);
            }
            ENDHLSL
        }
    }
}
