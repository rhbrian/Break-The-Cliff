// Leaves and grass on small cut-out cards: light shines through them and they sway a little.
Shader "BreakTheCliff/LeafCards"
{
    Properties
    {
        [MainTexture] _BaseMap ("Leaves", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _TintB ("Second Tint", Color) = (1,1,1,1)
        _NewColor ("Replace Color With", Color) = (1,1,1,1)
        _Replace ("Replace Amount", Range(0,1)) = 0
        _Cutoff ("Cutoff", Range(0,1)) = 0.35
        _Through ("Light Through Leaves", Range(0,2)) = 0.8
        _Sway ("Sway", Range(0,0.3)) = 0.04
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Mist.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _TintB, _NewColor;
            half _Replace, _Cutoff, _Through, _Sway;
        CBUFFER_END
        // color.r: shade inside the crown, color.g: random per card, color.b: how freely it moves
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 color : COLOR; };

        float3 Place(Attributes v)
        {
            float3 p = TransformObjectToWorld(v.positionOS.xyz);
            float t = _Time.y;
            p += float3(sin(t * 1.1 + p.x * 0.35 + p.z * 0.2), 0.35 * sin(t * 1.9 + p.x), cos(t * 0.9 + p.z * 0.4)) * _Sway * v.color.b;
            return p;
        }
        Varyings vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            o.positionWS = Place(v);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uv = v.uv;
            o.color = v.color;
            return o;
        }
        half4 Leaf(float2 uv)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
            clip(c.a - _Cutoff);
            return c;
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
            half4 frag(Varyings i) : SV_Target
            {
                half3 base = Leaf(i.uv).rgb * lerp(_BaseColor.rgb, _TintB.rgb, i.color.g) * (0.8 + 0.4 * i.color.g);
                base = lerp(base, Luminance(base) * _NewColor.rgb, _Replace);
                float3 n = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half wrap = saturate(dot(n, light.direction) * 0.6 + 0.4);
                half through = pow(saturate(dot(-view, light.direction)), 3) * _Through;
                half shadow = lerp(0.12, 1, light.shadowAttenuation);
                half3 color = base * (light.color * (wrap + through) * shadow * i.color.r + SampleSH(n) * (0.35 + 0.65 * i.color.r));
                return half4(ApplyMist(color, i.positionWS), 1);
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
            struct ShadowVaryings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            ShadowVaryings shadowVert(Attributes v)
            {
                ShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(Place(v), _LightDirection, _LightDirection)));
                o.uv = v.uv;
                return o;
            }
            half4 shadowFrag(ShadowVaryings i) : SV_Target { Leaf(i.uv); return 0; }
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
            float depthFrag(Varyings i) : SV_Target { Leaf(i.uv); return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment normalsFrag
            #pragma multi_compile_instancing
            half4 normalsFrag(Varyings i) : SV_Target { Leaf(i.uv); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
