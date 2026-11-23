Shader "Zelda/Effects/OriginalItem"
{
    Properties
    {
        _BaseMap("Source sampler 0", 2D) = "white" {}
        _DetailMap("Source sampler 1", 2D) = "white" {}
        _GlowMap("Source sampler 2", 2D) = "white" {}
        _CurveMap("Source color and alpha curves", 2D) = "white" {}
        _Mode("Decoded item shader variant", Float) = 0
        _InfiniteLife("Source infinite life", Float) = 0
        _EffectSeconds("Local effect elapsed seconds", Float) = 0
        _SmokeDensity("ELink smoke density steady state", Float) = 1
        _EventAlpha("ELink event alpha", Float) = 1
        _EmitterColor0("Absolute emitter color 0", Vector) = (1,1,1,1)
        _EmitterColor1("Absolute emitter color 1", Vector) = (1,1,1,1)
        _SourceGeometry("Source plane type, velocity extension, center XY", Vector) = (0,0,0,0)
        _SourcePrimitive("Source plane stored in mesh UV3/4", Float) = 0
        _SourceDepthOffset("Source camera depth offset", Float) = 0
        _EmitterFadeIn("Source emitter alpha fade seconds", Float) = 0
        _SourceParameter("Source shader parameters", Vector) = (0,0,0,0)
        _NearDistance("Source near-distance alpha", Vector) = (0,0,0,0)
        _RandomColorRows("Source randomized color palette counts", Vector) = (0,0,0,0)
        _AlphaMode("Source alpha operation", Float) = 0
        _ColorScale("Source RGB scale", Float) = 1
        _SparkDisplayPeak("Spark RGB peak", Float) = 0
        _SparkTint("Spark RGB tint", Vector) = (1,1,1,1)
        _SourceLife("Source lifetime in steps", Float) = 1
        _AlphaThreshold("Source alpha test threshold", Float) = 0
        _SoftParticleDistance("Soft intersection distance", Float) = 0
        _UvChannels("Source UV channels", Vector) = (0,0,0,0)
        _Uv0Transform("Sampler 0 scale and scroll", Vector) = (1,1,0,0)
        _Uv1Transform("Sampler 1 scale and scroll", Vector) = (1,1,0,0)
        _Uv2Transform("Sampler 2 scale and scroll", Vector) = (1,1,0,0)
        _Uv0Velocity("Sampler 0 scale and scroll increments", Vector) = (0,0,0,0)
        _Uv1Velocity("Sampler 1 scale and scroll increments", Vector) = (0,0,0,0)
        _Uv2Velocity("Sampler 2 scale and scroll increments", Vector) = (0,0,0,0)
        _Uv0Random("Sampler 0 scale and scroll randomness", Vector) = (0,0,0,0)
        _Uv1Random("Sampler 1 scale and scroll randomness", Vector) = (0,0,0,0)
        _Uv2Random("Sampler 2 scale and scroll randomness", Vector) = (0,0,0,0)
        _Uv0Rotation("Sampler 0 rotation", Vector) = (0,0,0,0)
        _Uv1Rotation("Sampler 1 rotation", Vector) = (0,0,0,0)
        _Uv2Rotation("Sampler 2 rotation", Vector) = (0,0,0,0)
        _Uv0Wrap("Sampler 0 wrap modes", Vector) = (0,0,0,0)
        _Uv1Wrap("Sampler 1 wrap modes", Vector) = (0,0,0,0)
        _Uv2Wrap("Sampler 2 wrap modes", Vector) = (0,0,0,0)
        _Uv0Grid("Sampler 0 grid and repeat", Vector) = (1,1,1,1)
        _Uv1Grid("Sampler 1 grid and repeat", Vector) = (1,1,1,1)
        _Uv2Grid("Sampler 2 grid and repeat", Vector) = (1,1,1,1)
        _Uv0Pattern("Sampler 0 pattern parameters", Vector) = (1,0,1,0)
        _Uv1Pattern("Sampler 1 pattern parameters", Vector) = (1,0,1,0)
        _Uv2Pattern("Sampler 2 pattern parameters", Vector) = (1,0,1,0)
        _Uv0Frames("Sampler 0 pattern table and mirror", Vector) = (1,0,0,0)
        _Uv1Frames("Sampler 1 pattern table and mirror", Vector) = (1,0,0,0)
        _Uv2Frames("Sampler 2 pattern table and mirror", Vector) = (1,0,0,0)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test", Float) = 4
        [Toggle] _ZWrite("Depth write", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_SrcBlend] [_DstBlend]
            ZTest [_ZTest]
            ZWrite [_ZWrite]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_GlowMap); SAMPLER(sampler_GlowMap);
            TEXTURE2D(_CurveMap); SAMPLER(sampler_CurveMap);
            CBUFFER_START(UnityPerMaterial)
                float _Mode, _InfiniteLife, _EffectSeconds, _SmokeDensity;
                float _EmitterFadeIn;
                float _EventAlpha, _AlphaMode, _ColorScale, _SourceLife;
                float _SparkDisplayPeak;
                float4 _SparkTint;
                float4 _SourceParameter, _NearDistance, _RandomColorRows;
                float4 _EmitterColor0, _EmitterColor1, _SourceGeometry;
                float _SourcePrimitive, _SourceDepthOffset;
                float _AlphaThreshold, _SoftParticleDistance;
                float4 _CurveMap_TexelSize;
                float4 _UvChannels;
                float4 _Uv0Transform, _Uv1Transform, _Uv2Transform;
                float4 _Uv0Velocity, _Uv1Velocity, _Uv2Velocity;
                float4 _Uv0Random, _Uv1Random, _Uv2Random;
                float4 _Uv0Rotation, _Uv1Rotation, _Uv2Rotation;
                float4 _Uv0Wrap, _Uv1Wrap, _Uv2Wrap;
                float4 _Uv0Grid, _Uv1Grid, _Uv2Grid;
                float4 _Uv0Pattern, _Uv1Pattern, _Uv2Pattern;
                float4 _Uv0Frames, _Uv1Frames, _Uv2Frames;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                float4 sourcePlane : TEXCOORD1; // Old assets pack age/seed here, newer assets pack UV3/UV4.
                float4 ageRandomInvLifeCenterX : TEXCOORD2;
                float4 centerYZVelocityXY : TEXCOORD3;
                float4 velocityZSizeXYZ : TEXCOORD4;
                float3 rotation : TEXCOORD5;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 ageRandomInvLife : TEXCOORD1;
                half4 color : COLOR;
                float eyeDepth : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float sourceSizeX : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            bool UsesLegacyParticleData()
            {
                return _CurveMap_TexelSize.w == 4.0;
            }
            float3 SourceRotation(float3 position, float3 rotationRadians)
            {
                // Original directional VS91/92 uses Rx * Rz * Ry, not Unity's Euler order.
                float3 s, c;
                sincos(rotationRadians, s, c);
                position = float3(c.y * position.x + s.y * position.z, position.y, -s.y * position.x + c.y * position.z);
                position = float3(c.z * position.x - s.z * position.y, s.z * position.x + c.z * position.y, position.z);
                return float3(position.x, c.x * position.y - s.x * position.z, s.x * position.y + c.x * position.z);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                bool legacy = UsesLegacyParticleData();
                float3 centerWS = legacy ? positionWS : TransformObjectToWorld(float3(input.ageRandomInvLifeCenterX.w, input.centerYZVelocityXY.xy));
                float3 velocityWS = legacy ? 0.0 : TransformObjectToWorldDir(float3(input.centerYZVelocityXY.zw, input.velocityZSizeXYZ.x), false);
                float3 size = legacy ? 0.0 : input.velocityZSizeXYZ.yzw;
                float3 toCamera = _WorldSpaceCameraPos - centerWS;
                float distanceToCenter = max(length(toCamera), 0.00001);
                float3 towardCamera = dot(toCamera, toCamera) > 0.00000001 ? toCamera / distanceToCenter : UNITY_MATRIX_V[2].xyz;
                float sourcePerspective = abs(1.0 - _SourceDepthOffset / distanceToCenter);
                float3 offset = positionWS - centerWS;
                bool directional = !legacy && abs(_SourceGeometry.x - 5.0) < 0.1;
                bool shockWave = !legacy && abs(_Mode - 24.0) < 0.1;
                if (directional || shockWave)
                {
                    float3 plane = _SourcePrimitive > 0.5 ? input.sourcePlane.xyz : float3(input.uv.xy - 0.5, 0.0);
                    plane.xy += _SourceGeometry.zw * 0.5;
                    plane *= size;
                    float3 up, right, normal;
                    if (directional && dot(velocityWS, velocityWS) > 0.00000001)
                    {
                        up = normalize(velocityWS);
                        right = cross(up, -UNITY_MATRIX_V[2].xyz);
                        if (dot(right, right) < 0.00000001) right = cross(up, UNITY_MATRIX_V[1].xyz);
                        right = normalize(right);
                        normal = cross(right, up);
                    }
                    else
                    {
                        // Zero velocity retains a finite plane; no stock Stretch collapse.
                        normal = towardCamera;
                        right = cross(UNITY_MATRIX_V[1].xyz, normal);
                        if (dot(right, right) < 0.00000001) right = cross(UNITY_MATRIX_V[0].xyz, normal);
                        right = normalize(right);
                        up = cross(normal, right);
                    }
                    if (directional) plane = SourceRotation(plane, input.rotation);
                    offset = (right * plane.x + up * plane.y + normal * plane.z) * sourcePerspective;
                }
                // Source VS88/91/94 and BombFruit3: projected radial extension by velocity per source step.
                if (_SourceGeometry.y > 0.0 && dot(velocityWS, velocityWS) > 0.00000001 && dot(offset, offset) > 0.00000001)
                    offset += (velocityWS / 30.0) * _SourceGeometry.y * dot(normalize(velocityWS), normalize(offset));
                if (directional || shockWave) offset += towardCamera * _SourceDepthOffset;
                positionWS = centerWS + offset;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.uv = input.uv;
                output.ageRandomInvLife = legacy ? float3(input.sourcePlane.xy, 0.0) : input.ageRandomInvLifeCenterX.xyz;
                output.color = input.color;
                output.positionWS = positionWS;
                output.sourceSizeX = size.x * sourcePerspective;
                return output;
            }
            float4 RandomValues(float seed)
            {
                // View-only stable variation, not a reproduction of the source RNG.
                return frac(sin(seed * 123.4567 + float4(1, 2, 3, 4)) * 43758.5453);
            }
            float WrapUV(float value, float mode)
            {
                if (mode < 0.5) return saturate(value);
                if (mode < 1.5) return frac(value);
                return 1.0 - abs(frac(value * 0.5) * 2.0 - 1.0);
            }
            float2 SourceUV(float2 uv, float steps, float seed, float4 transform,
                float4 velocity, float4 randomness, float4 rotation, float4 wrap,
                float4 grid, float4 pattern, float4 frames)
            {
                float4 random = RandomValues(seed);
                float4 variation = random * 2.0 - 1.0;
                float2 scale = transform.xy + randomness.xy * variation.xy + velocity.xy * steps;
                float2 scroll = transform.zw + randomness.zw * variation.zw + velocity.zw * steps;
                float angle = rotation.x + rotation.y * steps + rotation.z * variation.x;
                float sine, cosine;
                sincos(angle, sine, cosine);
                if (frames.z > 0.5 && random.z < 0.5) uv.x = 1.0 - uv.x;
                if (frames.w > 0.5 && random.w < 0.5) uv.y = 1.0 - uv.y;
                float2 centered = uv - 0.5;
                float2 rotated = float2(cosine * centered.x - sine * centered.y,
                    sine * centered.x + cosine * centered.y) + 0.5;
                float2 divisions = max(grid.xy, 1.0);
                float2 ratio = grid.zw / divisions;
                // Current source tables are identity or all-zero. Keep the selected
                // random frame stable; source loop-random reseeding is not reproduced.
                float frame = pattern.y > 3.5 && frames.y > 0.5
                    ? floor(random.y * max(1.0, frames.x)) : 0.0;
                if (pattern.y > 2.5 && pattern.y < 3.5)
                    frame = fmod(floor(steps / max(1.0, pattern.z)), max(1.0, frames.x));
                float2 tile = float2(fmod(frame, divisions.x), floor(frame / divisions.x));
                float2 result = (rotated * ratio - 0.5) * scale + tile / divisions - scroll + 0.5;
                return float2(WrapUV(result.x, wrap.x), WrapUV(result.y, wrap.y));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Infinite source particles can supply NaN AgePercent (infinite/infinite).
                // Sanitize before arithmetic as well as selecting the clock: a flattened
                // branch or a lerp must never mix NaN into the valid local effect time.
                float finiteAge = input.ageRandomInvLife.x;
                if (!isfinite(finiteAge)) finiteAge = 0.0;
                bool legacy = UsesLegacyParticleData();
                float invLife = input.ageRandomInvLife.z;
                float lifeSteps = isfinite(invLife) && invLife > 0.0 ? 30.0 / invLife : _SourceLife;
                float steps = saturate(finiteAge) * lifeSteps;
                [branch] if (_InfiniteLife > 0.5) steps = _EffectSeconds * 30.0;
                float age = saturate(finiteAge);
                // Original 12188 uses 0x4D800000 source steps for InfiniteLife.
                [branch] if (_InfiniteLife > 0.5) age = saturate(steps / 268435456.0);
                float curveU = age * (127.0 / 128.0) + (0.5 / 128.0);
                float rowHeight = _CurveMap_TexelSize.y;
                float color0Row = 0.5 * rowHeight;
                float color1Row = 1.5 * rowHeight;
                float4 c0 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, color0Row));
                float4 c1 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, color1Row));
                float4 param0 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, 2.5 * rowHeight));
                float customDisplacement = legacy ? 1.0 : SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, 4.5 * rowHeight)).x;
                float seed = input.ageRandomInvLife.y;
                float paletteRandom = RandomValues(seed).x;
                if (_RandomColorRows.x > 0.5)
                    c0.rgb = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2((floor(paletteRandom * _RandomColorRows.x) + 0.5) / _RandomColorRows.x, color0Row)).rgb;
                if (_RandomColorRows.y > 0.5)
                    c1.rgb = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2((floor(paletteRandom * _RandomColorRows.y) + 0.5) / _RandomColorRows.y, color1Row)).rgb;
                c0 *= _EmitterColor0;
                c1 *= _EmitterColor1;
                float2 uv0 = SourceUV(_UvChannels.x > 0.5 ? input.uv.zw : input.uv.xy, steps, seed, _Uv0Transform, _Uv0Velocity, _Uv0Random, _Uv0Rotation, _Uv0Wrap, _Uv0Grid, _Uv0Pattern, _Uv0Frames);
                float2 uv1 = SourceUV(_UvChannels.y > 0.5 ? input.uv.zw : input.uv.xy, steps, seed + 0.31415, _Uv1Transform, _Uv1Velocity, _Uv1Random, _Uv1Rotation, _Uv1Wrap, _Uv1Grid, _Uv1Pattern, _Uv1Frames);
                float2 uv2 = SourceUV(_UvChannels.z > 0.5 ? input.uv.zw : input.uv.xy, steps, seed + 0.62830, _Uv2Transform, _Uv2Velocity, _Uv2Random, _Uv2Rotation, _Uv2Wrap, _Uv2Grid, _Uv2Pattern, _Uv2Frames);
                float4 t0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0);
                float4 t1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv1);
                float4 t2 = SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, uv2);
                float3 color = c0.rgb;
                float alpha = saturate(t0.a * c0.a);
                float vertexAlpha = input.color.a;
                float distanceToCamera = distance(input.positionWS, _WorldSpaceCameraPos);
                float depthGap = 1e6;
                float soft = 1.0;
                if (_CameraDepthTexture_TexelSize.z > 4.0 && _CameraDepthTexture_TexelSize.w > 4.0)
                {
                    depthGap = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams) - input.eyeDepth;
                    if (_SoftParticleDistance > 0.0) soft = saturate(depthGap / _SoftParticleDistance);
                }
                // BNSH core operations from retained GLSL. Spatial-light coupling in the
                // ExplosionSmoke/Stripe variants remains an explicit Unity adaptation.
                // Environment cube, native fog,
                // deferred light buffers and global exposure use neutral factors here.
                if (_Mode < 0.5) // BombFruit shader 1: smoke, dual mask dissolve and additive RGB.
                {
                    color = c1.rgb + t1.rgb * t0.rgb * t0.rgb * c0.rgb;
                    alpha = saturate((t0.a * t1.a - c0.a) * 4.0) * c1.a;
                }
                else if (_Mode < 1.5) // BombFruit shader 2: spike adds Color1 rather than lerping.
                    color = c1.rgb + t0.rgb * t0.rgb * c0.rgb;
                else if (_Mode < 2.5) color = lerp(c1.rgb, c0.rgb, t0.rgb * t0.rgb);
                else if (_Mode < 3.5) color = lerp(c1.rgb, c0.rgb, t0.rgb);
                else if (_Mode < 11.5) // SmokeBomb shaders 0/1: original three-mask subtraction.
                {
                    color = lerp(c1.rgb, c0.rgb, pow(saturate(distanceToCamera / 10.0), 3.0));
                    alpha = saturate(c1.a * (clamp(saturate(t0.a - t1.a) * t2.a, _SourceParameter.x, 0.5) - 0.08) * c0.a * vertexAlpha * 2.38095236);
                    vertexAlpha = 1.0;
                }
                else if (_Mode < 12.5) // SmokeBomb shader 2: original distortion + alpha.
                {
                    t1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv1 + (t0.rg * 2.0 - 1.0) * _SourceParameter.xy * customDisplacement);
                    color = lerp(c1.rgb, c0.rgb, t1.rgb);
                    alpha = saturate(t1.a * c0.a);
                }
                else if (_Mode < 13.5) // SmokeBomb shader 3: source density erosion and displaced alpha.
                {
                    float4 displaced = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0 + t1.ra * _SourceParameter.xy);
                    float edge = max(0.00001, param0.y - param0.x);
                    float opacity = saturate((displaced.a * c0.a - param0.x) / edge);
                    float densityMask = saturate((t2.a - (1.0 - _SmokeDensity)) * 10.0);
                    color = lerp(c1.rgb, c0.rgb, t1.a);
                    alpha = saturate(opacity * densityMask);
                }
                else if (_Mode < 14.5) alpha = saturate(c0.a); // Source ring has no texture; mesh alpha is authored.
                else if (_Mode < 20.5) alpha = saturate(c0.a); // deferred PointLight metadata, renderer disabled.
                else if (_Mode < 21.5) // Explosion shader 87: paired source dissolve masks.
                {
                    float gradient = 1.0 - uv2.y;
                    float3 baseColor = c1.rgb * (0.5 + 0.5 * t1.r);
                    float weight = gradient * saturate(param0.x * (smoothstep(0.0, 1.0, saturate(gradient)) * t0.a - c1.a));
                    color = lerp(baseColor, c0.rgb, weight);
                    alpha = saturate((t1.a * t2.a - c0.a) * param0.x);
                }
                else if (_Mode < 22.5) // Explosion shader 88: original array atlas, noise displacement, dual-color dissolve.
                {
                    float2 distortion = (t0.ra * 2.0 - 1.0) * param0.x;
                    t1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv1 + distortion);
                    t2 = SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, uv2 + distortion * 1.25);
                    float threshold = saturate((t2.a + saturate(t1.r * -t1.a + 0.85)) * 0.5 - param0.y) * 6.0;
                    color = lerp(t1.g * c1.rgb, c0.rgb, saturate(threshold));
                    alpha = saturate(t1.a * (t2.a - c0.a) * c1.a * 6.0);
                }
                else if (_Mode < 23.5) // Explosion shader 89: squared alpha controls HDR two-color glow.
                {
                    float weight = t0.a * t0.a;
                    color = lerp(c1.rgb, c0.rgb, weight);
                    float fade = _SourceParameter.x > 0.0 ? saturate((depthGap - (1.0 - sqrt(sqrt(max(t0.a, 0.0)))) * _SourceParameter.x) * 2.0 / _SourceParameter.x) : 1.0;
                    alpha = smoothstep(0.0, 1.0, fade) * weight;
                }
                else if (_Mode < 24.5) // Explosion shader 90: authored vertex color controls shockwave.
                {
                    color = lerp(c1.rgb, c0.rgb, input.color.r * input.color.r);
                    // Source90.frag: depth sphere slice, then two distinct clamps with Anim1(15,.25,10).
                    float radius = max(0.00001, input.sourceSizeX * 0.25);
                    float slice = sqrt(saturate((depthGap - radius * input.color.r * input.color.r) / radius));
                    float mask = saturate(t0.a * slice - c0.a) * saturate(vertexAlpha - c1.a);
                    alpha = legacy ? saturate(t0.a - c0.a) * saturate(vertexAlpha - c1.a)
                        : saturate(saturate(mask * param0.x) * param0.y);
                    vertexAlpha = 1.0;
                }
                else if (_Mode < 25.5) color = input.color.rgb * c0.rgb;
                else if (_Mode < 26.5) color = lerp(c1.rgb, c0.rgb, 1.0 - t0.rgb) * input.color.rgb;
                else if (_Mode < 27.5) // Explosion shader 93: source two-channel noise displaces Spike_3.
                {
                    t1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv1 + (t0.rg * 2.0 - 1.0) * _SourceParameter.xy * customDisplacement);
                    color = lerp(c1.rgb, c0.rgb, t1.rgb);
                    alpha = saturate(t1.a * c0.a);
                }
                else // Opaque stone fragments retain the atlas alpha for the cutout below.
                {
                    color = t0.rgb * c0.rgb;
                    alpha = saturate(t0.a * c0.a * c1.a);
                }
                if (_NearDistance.z > 0.5) alpha *= saturate((distanceToCamera - _NearDistance.x) / max(0.00001, _NearDistance.y - _NearDistance.x));
                alpha *= vertexAlpha * soft * _EventAlpha;
                if (_EmitterFadeIn > 0.0) alpha *= saturate(_EffectSeconds / _EmitterFadeIn);
                float3 radiance = color * _ColorScale;
                if (_SparkDisplayPeak > 0.0)
                {
                    float2 fromCenter = abs(input.uv.xy * 2.0 - 1.0);
                    float width = lerp(1.0, 0.14, fromCenter.y * fromCenter.y);
                    alpha *= (1.0 - smoothstep(0.12, 1.0, fromCenter.x / width))
                        * (1.0 - smoothstep(0.27, 1.0, fromCenter.y));
                    radiance *= _SparkTint.rgb;
                    float peak = max(radiance.r, max(radiance.g, radiance.b));
                    radiance *= _SparkDisplayPeak / max(_SparkDisplayPeak, peak);
                }
                clip(alpha - max(_AlphaThreshold, 0.00001));
                return half4(radiance, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
