// Realistic, worn surfaces for models without texture coordinates: photo textures projected from three sides,
// large scale stains, and moss that settles on upward faces.
Shader "BreakTheCliff/Weathered"
{
    Properties
    {
        [MainTexture] _BaseMap ("Color", 2D) = "white" {}
        [NoScaleOffset] _NormalMap ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _ArmMap ("Occlusion Roughness Metal", 2D) = "white" {}
        [NoScaleOffset] _MossMap ("Moss", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Saturation ("Saturation", Range(0,1.5)) = 1
        _Scale ("Repeats per Meter", Float) = 0.5
        _NormalStrength ("Normal Strength", Range(0,2)) = 1
        _Roughness ("Roughness", Range(0,1.5)) = 1
        _Moss ("Moss", Range(0,1)) = 0
        _Stain ("Stains", Range(0,1)) = 0.5
        [Toggle] _FollowObject ("Texture Moves With Object", Float) = 0
        [HDR] _Glow ("Glow", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Mist.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        TEXTURE2D(_ArmMap); TEXTURE2D(_MossMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Glow;
            float _Scale;
            half _Saturation, _NormalStrength, _Roughness, _Moss, _Stain, _FollowObject;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 mapPos : TEXCOORD2;
            float3 mapNormal : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            float3 size = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
            bool follow = _FollowObject > 0.5;
            o.mapPos = follow ? v.positionOS.xyz * size : o.positionWS;
            o.mapNormal = follow ? v.normalOS / size : o.normalWS;
            return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 Three(TEXTURE2D_PARAM(map, samp), float3 p, float3 w)
            {
                return SAMPLE_TEXTURE2D(map, samp, p.zy) * w.x + SAMPLE_TEXTURE2D(map, samp, p.xz) * w.y + SAMPLE_TEXTURE2D(map, samp, p.xy) * w.z;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 mapN = normalize(i.mapNormal), n = normalize(i.normalWS);
                float3 w = pow(abs(mapN), 6); w /= w.x + w.y + w.z;
                float3 p = i.mapPos * _Scale;

                half3 base = Three(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), p, w).rgb;
                half3 arm = Three(TEXTURE2D_ARGS(_ArmMap, sampler_BaseMap), p, w).rgb;
                base = lerp(Luminance(base).xxx, base, _Saturation) * _BaseColor.rgb;

                float broad = Noise(i.mapPos * 0.45) * 0.6 + Noise(i.mapPos * 1.7) * 0.4;
                base *= lerp(1, 0.55 + 0.75 * broad, _Stain);

                half roughness = saturate(arm.g * _Roughness);
                float up = saturate(n.y * 1.3 - 0.15);
                float detail = Luminance(base) * 0.8;
                float moss = _Moss * smoothstep(0.42, 0.62, up * 0.38 + Noise(i.positionWS * 0.9) * 0.38 + Noise(i.positionWS * 5) * 0.20 - detail * 0.12);
                half3 mossColor = Three(TEXTURE2D_ARGS(_MossMap, sampler_BaseMap), i.mapPos * 0.8, w).rgb * half3(0.72, 0.78, 0.52);
                base = lerp(base, mossColor, moss);
                roughness = lerp(roughness, 0.95, moss);

                // Bend the surface normal by the three projected normal maps.
                half3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, p.zy), _NormalStrength);
                half3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, p.xz), _NormalStrength);
                half3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, p.xy), _NormalStrength);
                float3 bend = float3(0, tx.y, tx.x) * w.x + float3(ty.x, 0, ty.y) * w.y + float3(tz.x, tz.y, 0) * w.z;
                if (_FollowObject > 0.5) bend = TransformObjectToWorldDir(bend, false) / max(length(UNITY_MATRIX_M._m00_m10_m20), 0.001);
                n = normalize(n + bend);

                InputData data = (InputData)0;
                data.positionWS = i.positionWS;
                data.positionCS = i.positionCS;
                data.normalWS = n;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                data.bakedGI = SampleSH(n);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                data.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(base);
                s.smoothness = 1 - roughness;
                s.occlusion = arm.r;
                s.emission = _Glow.rgb * base;
                s.alpha = 1;
                half4 color = UniversalFragmentPBR(data, s);
                return half4(ApplyMist(color.rgb, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 shadowVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS), _LightDirection)));
            }
            half4 shadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            float depthFrag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment normalsFrag
            #pragma multi_compile_instancing
            half4 normalsFrag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
