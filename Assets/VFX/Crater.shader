// Draws a dent into a surface without changing the surface's own mesh. See ImpactCraters.cs.
// The opening marks the stencil where it is visible, and the bowl behind it is then drawn through that mark.
Shader "BreakTheCliff/Crater"
{
    Properties
    {
        _Bias ("Pull toward the camera (m)", Float) = 0.015
        [HideInInspector] _Outward ("Outward", Vector) = (0,0,1,0)
        [HideInInspector] _StencilRef ("Stencil Ref", Float) = 0
        [HideInInspector] _StencilComp ("Stencil Comp", Float) = 8
        [HideInInspector] _StencilPass ("Stencil Pass", Float) = 0
        [HideInInspector] _ZTest ("ZTest", Float) = 4
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Stencil { Ref [_StencilRef] Comp [_StencilComp] Pass [_StencilPass] }
            ZTest [_ZTest]
            ZWrite Off
            Cull Back
            ColorMask [_ColorMask]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Outward;
                float _Bias, _StencilRef, _StencilComp, _StencilPass, _ZTest, _ColorMask;
            CBUFFER_END
            float _ToonLight;   // 1 in scenes that use the anime look, see ToonStyle.cs
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fog : TEXCOORD2; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                // Compare depth as if a little closer, so pieces that have shifted do not poke through.
                float4 closer = TransformWorldToHClip(o.positionWS + normalize(GetCameraPositionWS() - o.positionWS) * _Bias);
                o.positionCS.z = closer.z / closer.w * o.positionCS.w;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // The bowl is inside the object, so look up the shadow just in front of the surface instead.
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS + _Outward.xyz * 0.12));
                float3 n = SafeNormalize(i.normalWS);
                half3 lit = light.color * (saturate(dot(n, light.direction)) * light.shadowAttenuation) + SampleSH(n);
                half band = smoothstep(0.01, 0.09, dot(n, light.direction)) * smoothstep(0.35, 0.65, light.shadowAttenuation);
                half3 toon = lerp(half3(0.62, 0.60, 0.80) * (0.55 + 0.45 * SampleSH(n)), light.color, band);
                return half4(MixFog(i.color.rgb * lerp(lit, toon, _ToonLight), i.fog), 1);
            }
            ENDHLSL
        }
    }
}
