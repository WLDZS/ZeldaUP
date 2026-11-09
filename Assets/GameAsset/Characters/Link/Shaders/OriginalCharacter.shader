Shader "Zelda/Characters/OriginalCharacter"
{
    Properties
    {
        [MainTexture] _BaseMap("Existing albedo reference", 2D) = "white" {}
        [MainColor] _BaseColor("View tint / hit flash", Color) = (1,1,1,1)
        [HideInInspector] _BumpMap("Existing normal reference", 2D) = "bump" {}
        [HideInInspector] _BumpScale("Existing normal scale", Float) = 1
        _SourceAlbedo("Original sampler _a0", 2D) = "white" {}
        _SourceNormal("Original sampler _n0 (raw RG)", 2D) = "gray" {}
        _SourceSpm("Original sampler _s0", 2D) = "white" {}
        _SourceAO("Original packed skin sampler _ao0", 2D) = "white" {}
        _SourceTintMask("Original sampler _gn1", 2D) = "white" {}
        _SourceTattoo("Original sampler _gn2", 2D) = "black" {}
        _SourceEyeShadow("Original sampler _sd0", 2D) = "white" {}
        _SourceEmissionMask("Original sampler _e0", 2D) = "black" {}
        _SourceEmissionColor("Original sampler _t0", 2D) = "white" {}
        _SourceColor0("Original p_const_color0", Vector) = (1,1,1,1)
        _SourceColor1("Original p_const_color1", Vector) = (1,1,1,1)
        _SourceColor2("Original p_const_color2", Vector) = (1,1,1,1)
        _SourceColor3("Original p_const_color3", Vector) = (1,1,1,1)
        _SourceColor4("Original p_const_color4", Vector) = (1,1,1,1)
        _SourceValues0("Original p_const_value0..3", Vector) = (1,1,1,1)
        _SourceValues1("Original p_const_value4..7", Vector) = (1,1,1,1)
        _SourceFlags("Raw normal, GBuffer mask mode, tattoo, emission", Vector) = (1,0,0,0)
        _SourceUvChannels("Normal, Spm, AO, emission color use UV1", Vector) = (0,0,0,0)
        [Enum(Cloth,0,Skin,1,Hair,2,Eye,3)] _SourceType("Original material family", Float) = 0
        _SourceTint("Original tint expression enabled", Float) = 0
        _SourceVertexBlend("Original ornament vertex blend", Float) = 0
        _SourceEyeUv("Original eye spec SRT scale and rotation", Vector) = (-9,-9,3.14159265,0)
        _SourceSpecSrt("Original p_tex_srt3 scale, rotation and mode", Vector) = (1,1,0,0)
        _SourceGBufferFlags("Original GBuffer low flags", Float) = 4
        _CharacterMainLightScale("Unity character sunlight scale", Range(0,2)) = 1
        _SourceShadowScale("Scene p_dynamic_depth_shadow_scale", Float) = 1
        _SourceShadowOff("Scene p_dynamic_depth_shadow_off", Float) = 0
        _EmissionMap("View emission / hit flash", 2D) = "white" {}
        [HDR] _EmissionColor("View emission / hit flash color", Color) = (0,0,0,0)
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha test", Float) = 0
        _Cutoff("Source alpha threshold", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Source face culling", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "OriginalDeferredCharacter.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SourceAlbedo); SAMPLER(sampler_SourceAlbedo);
        TEXTURE2D(_SourceNormal); SAMPLER(sampler_SourceNormal);
        TEXTURE2D(_SourceSpm); SAMPLER(sampler_SourceSpm);
        TEXTURE2D(_SourceAO); SAMPLER(sampler_SourceAO);
        TEXTURE2D(_SourceTintMask); SAMPLER(sampler_SourceTintMask);
        TEXTURE2D(_SourceTattoo); SAMPLER(sampler_SourceTattoo);
        TEXTURE2D(_SourceEyeShadow); SAMPLER(sampler_SourceEyeShadow);
        TEXTURE2D(_SourceEmissionMask); SAMPLER(sampler_SourceEmissionMask);
        TEXTURE2D(_SourceEmissionColor); SAMPLER(sampler_SourceEmissionColor);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        // Opt-in scene bridge for the original system deferred character consumer.
        // The binding supplies the two SceneShadingInfo colors; their runtime
        // values are not recoverable from the static material alone.
        float _OriginalCharacterLightingEnabled;
        float4 _OriginalCharacterAmbientTop, _OriginalCharacterAmbientBottom;
        float4 _OriginalCharacterSceneAdjust;
        float4 _OriginalMainLightColor;
        float _OriginalCharacterShadowBias;
        float _OriginalCharacterBaseLightRatio;
        float4 _OriginalCharacterFovyParam;
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _EmissionColor;
            float4 _SourceColor0, _SourceColor1, _SourceColor2, _SourceColor3, _SourceColor4;
            float4 _SourceValues0, _SourceValues1;
            float4 _SourceFlags, _SourceEyeUv, _SourceUvChannels, _SourceSpecSrt;
            float _SourceType, _SourceTint, _SourceShadowScale, _SourceShadowOff, _SourceVertexBlend;
            float _SourceGBufferFlags;
            float _CharacterMainLightScale;
            float _AlphaClip, _Cutoff, _BumpScale, _Cull;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv0 : TEXCOORD0;
            float2 uv1 : TEXCOORD1;
            float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float4 uv : TEXCOORD3;
            half fog : TEXCOORD4;
            half vertexMask : TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
            VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
            output.positionCS = position.positionCS;
            output.positionWS = position.positionWS;
            output.normalWS = normal.normalWS;
            output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
            output.uv = float4(TRANSFORM_TEX(input.uv0, _BaseMap), input.uv1);
            output.fog = ComputeFogFactor(position.positionCS.z);
            output.vertexMask = input.color.r;
            return output;
        }
        float3 SourceNormal(Varyings input)
        {
            float3 normal = normalize(input.normalWS);
            if (_SourceFlags.x < 0.5) return normal;
            // Source GBuffer programs decode signed 8-bit normals around 128/255,
            // not around 0.5; blue is reconstructed rather than sampled.
            float2 uv = lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.x);
            float2 xy = SAMPLE_TEXTURE2D(_SourceNormal, sampler_SourceNormal, uv).rg
                * (255.0 / 127.0) - (128.0 / 127.0);
            float3 local = float3(xy, sqrt(saturate(1.0 - dot(xy, xy))));
            if (_SourceVertexBlend > 0.5)
            {
                float2 customXY = _SourceColor3.xy * (255.0/127.0) - (128.0/127.0);
                float3 customNormal = float3(customXY,sqrt(saturate(1.0-dot(customXY,customXY))));
                local = normalize(lerp(local,customNormal,input.vertexMask*(1.0-saturate(_SourceValues0.w))));
            }
            float3 tangent = normalize(input.tangentWS.xyz);
            float3 bitangent = cross(normal, tangent) * input.tangentWS.w;
            return normalize(tangent * local.x + bitangent * local.y + normal * local.z);
        }
        float3 SourceAlbedo(Varyings input, out float alpha)
        {
            float4 base = SAMPLE_TEXTURE2D(_SourceAlbedo, sampler_SourceAlbedo, input.uv.xy);
            alpha = base.a * _BaseColor.a;
            float3 color = base.rgb;
            if (_SourceTint > 0.5)
            {
                float3 mask = SAMPLE_TEXTURE2D(_SourceTintMask, sampler_SourceTintMask, input.uv.xy).rgb;
                float4 tattoo = float4(0,0,0,0);
                if (_SourceFlags.z > 0.5)
                    tattoo = SAMPLE_TEXTURE2D(_SourceTattoo, sampler_SourceTattoo, input.uv.zw);
                // Face and Raul skin expression, recovered from GBuffer output1.
                float3 tint = (1.0 - saturate(mask + tattoo.a)) * _SourceValues0.y;
                color = lerp(color, _SourceColor1.rgb, tint);
                color = lerp(color, tattoo.rgb, tattoo.a);
            }
            if (_SourceType > 2.5)
                color *= SAMPLE_TEXTURE2D(_SourceEyeShadow, sampler_SourceEyeShadow, input.uv.xy).rgb;
            if (_SourceVertexBlend > 0.5)
                color = lerp(color,_SourceColor2.rgb,input.vertexMask*(1.0-saturate(_SourceValues0.w)));
            return color * _BaseColor.rgb;
        }
        float SourceHairSpec(float3 normal, float3 tangent, float3 view, float3 light)
        {
            // Hair GBuffer: tangent-projected reflected view and a light-biased
            // half direction; exponent 60 is in the original instructions.
            float3 eye = -view;
            float3 halfDirection = normalize(eye + light * 200.0);
            float a = dot(tangent, halfDirection);
            float b = dot(tangent, reflect(eye, normal));
            float lobe = sqrt(saturate(1.0 - a*a)) * sqrt(saturate(1.0 - b*b)) - a*b;
            float facing = 1.0 - saturate(dot(eye, normal) + 1.0);
            return facing*facing * pow(saturate(lobe), 60.0);
        }
        float SourceEyeSpec(float2 uv, float3 light)
        {
            // The two procedural discs are from the eye GBuffer program. Eye
            // gaze/SRT animation remains a presentation adapter, not simulated.
            float sine, cosine;
            sincos(_SourceEyeUv.z, sine, cosine);
            float2 centered = (uv - 0.5) * _SourceEyeUv.xy;
            float2 projected = float2(cosine*centered.x - sine*centered.y,
                sine*centered.x + cosine*centered.y) + 0.5;
            float2 direction = normalize(float2(light.x, abs(light.y)) + float2(0.000001,0));
            float2 p0 = (2.0*projected - 1.0) * _SourceValues0.x + direction * _SourceValues0.y;
            float2 p1 = (2.0*projected - 1.0) * _SourceValues0.z + direction * _SourceValues0.w;
            float d0 = saturate(1.0 - dot(p0,p0));
            float d1 = saturate(1.0 - dot(p1,p1));
            return _SourceValues1.x * (saturate(saturate((d0 - 0.666670024)*12.0)*0.300000012 + d0*0.2)
                + saturate(saturate((d1 - 0.666670024)*12.0)*0.300000012 + d1*0.2));
        }
        float3 SourceHighlightColor(float3 albedo, float spec)
        {
            // Source material forward shaders lift maximum brightness and
            // remove chroma under highlights instead of adding a white Phong term.
            if (spec <= 0.0) return albedo;
            float maximum = max(max(albedo.r,albedo.g),albedo.b);
            float minimum = min(min(albedo.r,albedo.g),albedo.b) / max(maximum, 0.00000001);
            float chroma = 1.0 - minimum;
            float chromaScale = saturate(chroma * (1.0-spec)) / max(chroma, 0.00000001);
            float peak = saturate(maximum + spec * pow(abs(maximum),0.600000024) * (3.0*minimum + 1.0));
            return (maximum + (albedo-maximum)*chromaScale) * peak / max(maximum,0.00000001);
        }
        float SourceSpecPattern(Varyings input)
        {
            // Native VS passes (SRT3(SpmUV).x, .7*SRT3(SpmUV).x), not two
            // independently transformed UV components. The SRT data is native;
            // the centered transform is the explicit Unity matrix adapter until
            // the original CPU Maya matrix conversion is separately verified.
            float2 uv = lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.y);
            float sine, cosine;
            sincos(_SourceSpecSrt.z,sine,cosine);
            float2 centered = (uv-0.5)*_SourceSpecSrt.xy;
            float stripe = cosine*centered.x - sine*centered.y + 0.5;
            float2 q = frac(float2(stripe,stripe*0.699999988))-0.5;
            float2 shape = saturate(1.0-q*q);
            return shape.x*shape.x*shape.y*shape.y;
        }
        #include "OriginalCharacterDeferredBridge.hlsl"
        half4 Frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float alpha;
            float3 albedo = SourceAlbedo(input, alpha);
            #if defined(_ALPHATEST_ON)
                clip(alpha - _Cutoff);
            #endif
            float3 normal = SourceNormal(input);
            float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
            #else
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
            Light main = GetMainLight(shadowCoord);
            float4 spm = SAMPLE_TEXTURE2D(_SourceSpm, sampler_SourceSpm, lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.y));
            if (_SourceVertexBlend > 0.5)
                spm.r = lerp(spm.r,_SourceColor4.r,input.vertexMask*(1.0-saturate(_SourceValues0.w)));
            float visibility = lerp(main.shadowAttenuation,1.0,_SourceShadowOff);
            float3 color;
            if (_OriginalCharacterLightingEnabled > 0.5)
            {
                OriginalGBuffer payload = SourceMaterialPayload(input,albedo,normal,view,main,spm);
                OriginalDeferredInput nativeInputs = SourceDeferredInputs(input,payload,main,visibility);
                float4 sourceMain = OriginalDeferredEvaluate(nativeInputs);
                // Original main RGB blend: One + SrcAlpha * destination.
                color = sourceMain.rgb + sourceMain.a * payload.Emission;
            }
            else
            {
                float4 skinData = float4(1,1,1,1);
                if (_SourceFlags.y > 0.5 && _SourceFlags.y < 1.5)
                    skinData = SAMPLE_TEXTURE2D(_SourceAO, sampler_SourceAO, lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.z));
                float shadow = saturate((visibility * _SourceShadowScale - 0.349999994) * 8.0);
                float spec;
                if (_SourceType > 1.5 && _SourceType < 2.5)
                    spec = SourceHairSpec(normal, normalize(input.tangentWS.xyz), view, main.direction);
                else if (_SourceType > 2.5)
                    spec = SourceEyeSpec(input.uv.xy, TransformWorldToViewDir(main.direction));
                else
                {
                    float3 halfDirection = SafeNormalize(view * 2.0 + main.direction);
                    float exponent = _SourceType > 0.5 ? 20.0 : 6.0;
                    float control = _SourceType > 0.5 && _SourceFlags.y > 0.5 && _SourceFlags.y < 1.5 ? skinData.r : spm.r;
                    spec = pow(saturate(dot(normal,halfDirection)),exponent) * saturate((control-0.5)*4.0);
                }
                // Existing Unity fallback keeps its original highlight/SH/lux
                // bridge when this scene has not opted into the native consumer.
                float sourceMask = _SourceFlags.y < 0.5 ? 0.0 :
                    (_SourceFlags.y < 1.5 ? skinData.a : (_SourceFlags.y < 2.5 ? spm.g : 1.0));
                spec *= shadow * sourceMask;
                albedo = SourceHighlightColor(albedo, saturate(spec));
                float3 ambient = max(SampleSH(normal),0.0);
                float diffuse = saturate(dot(normal,main.direction));
                color = albedo * (ambient + main.color * diffuse * shadow * main.distanceAttenuation * INV_PI);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    for (uint index=0; index<count; index++)
                    {
                        Light light = GetAdditionalLight(index,input.positionWS);
                        color += albedo * light.color * saturate(dot(normal,light.direction))
                            * light.distanceAttenuation * light.shadowAttenuation * INV_PI;
                    }
                #endif
                if (_SourceFlags.w > 0.5)
                {
                    float mask = SAMPLE_TEXTURE2D(_SourceEmissionMask,sampler_SourceEmissionMask,input.uv.xy).r;
                    float3 nativeColor = SAMPLE_TEXTURE2D(_SourceEmissionColor,sampler_SourceEmissionColor,
                        lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.w)).rgb;
                    color += nativeColor * pow(abs(mask),_SourceValues1.w) * _SourceColor0.rgb * _SourceValues0.x
                        + _SourceValues1.x * _SourceColor1.rgb;
                }
            }
            #if defined(_EMISSION)
                color += SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,input.uv.xy).rgb * _EmissionColor.rgb;
            #endif
            return half4(MixFog(color,input.fog),alpha);
        }
        half4 AlphaOnly(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_SourceAlbedo,sampler_SourceAlbedo,input.uv.xy).a * _BaseColor.a - _Cutoff);
            #endif
            return 0;
        }
        half4 NormalOnly(Varyings input) : SV_Target
        {
            AlphaOnly(input);
            float3 normal = SourceNormal(input);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normal);
                return half4(PackFloat2To888(saturate(oct*0.5+0.5)),0);
            #else
                return half4(normal,0);
            #endif
        }
        float3 _LightDirection;
        float3 _LightPosition;
        Varyings ShadowVert(Attributes input)
        {
            Varyings output = Vert(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition-output.positionWS);
            #else
                float3 direction = _LightDirection;
            #endif
            output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS,output.normalWS,direction));
            #if UNITY_REVERSED_Z
                output.positionCS.z = min(output.positionCS.z,output.positionCS.w*UNITY_NEAR_CLIP_VALUE);
            #else
                output.positionCS.z = max(output.positionCS.z,output.positionCS.w*UNITY_NEAR_CLIP_VALUE);
            #endif
            return output;
        }
        ENDHLSL
        Pass
        {
            Name "OriginalCharacterForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment AlphaOnly
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment AlphaOnly
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment NormalOnly
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            ENDHLSL
        }
    }
}
