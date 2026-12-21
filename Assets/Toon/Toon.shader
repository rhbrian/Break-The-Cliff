// Anime style shading: light falls in soft-edged bands with tinted shadows, a bright rim and painted color variation.
Shader "BreakTheCliff/Toon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _ShadeTint ("Shadow Tint", Color) = (0.62,0.60,0.80,1)
        _BandEdge ("Shadow Edge", Range(-1,1)) = 0.05
        _BandSoft ("Edge Softness", Range(0.005,0.5)) = 0.04
        _RimColor ("Rim Color", Color) = (1,0.95,0.82,1)
        _RimStrength ("Rim Strength", Range(0,2)) = 0.35
        _RimWidth ("Rim Width", Range(0,1)) = 0.3
        _Paint ("Paint Variation", Range(0,1)) = 0.35
        _PaintTint ("Paint Tint", Color) = (1.0,0.93,0.82,1)
        _PaintScale ("Paint Strokes per Meter", Vector) = (0.6,0.6,0.6,0)
        _Grain ("Grain Lines", Range(0,1)) = 0
        [Toggle] _FollowObject ("Paint Moves With Object", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _ShadeTint, _RimColor, _PaintTint;
            float4 _PaintScale;
            half _BandEdge, _BandSoft, _RimStrength, _RimWidth, _Paint, _Grain, _FollowObject, _Cull;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 paintPos : TEXCOORD2;
            float fog : TEXCOORD3;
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
            o.paintPos = _FollowObject > 0.5 ? v.positionOS.xyz * size : o.positionWS;
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // Painted look: broad patches plus finer strokes, both with soft steps like brush marks.
                float3 p = i.paintPos * _PaintScale.xyz;
                float broad = Noise(p + 3.7 * Noise(p * 0.7));
                float fine = Noise(p * 5.3 + broad * 2);
                float strokes = smoothstep(0.35, 0.65, broad) * 0.65 + smoothstep(0.4, 0.6, fine) * 0.35;
                half3 base = _BaseColor.rgb;
                half3 painted = lerp(base * half3(0.86, 0.86, 0.93), saturate(base * 1.10) * _PaintTint.rgb, strokes);
                base = lerp(base, painted, _Paint);
                float g = Noise(p * float3(7, 7, 7) + 9 * Noise(p));
                base *= 1 - _Grain * 0.30 * smoothstep(0.60, 0.68, g);

                // The shadow edge wobbles slightly with the paint so it does not look machine cut.
                float facing = dot(n, light.direction) + (fine - 0.5) * 0.10 * _Paint;
                half lit = smoothstep(_BandEdge - _BandSoft, _BandEdge + _BandSoft, facing);
                half bright = smoothstep(0.62, 0.62 + _BandSoft * 2, facing);
                half shadow = smoothstep(0.35, 0.65, light.shadowAttenuation);
                lit *= shadow;
                half3 ambient = SampleSH(n);
                half3 shade = base * _ShadeTint.rgb * (0.50 + 0.55 * ambient);
                half3 sun = base * light.color * (0.86 + 0.10 * saturate(facing) + 0.06 * bright);
                half3 color = lerp(shade, sun, lit);

                float edge = 1 - saturate(dot(n, view));
                half rim = smoothstep(1 - _RimWidth, 1 - _RimWidth * 0.6, edge) * (0.25 + 0.75 * lit) * saturate(facing + 0.6);
                color += _RimColor.rgb * base * rim * _RimStrength;
                return half4(MixFog(color, i.fog), 1);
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
                float4 cs = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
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
