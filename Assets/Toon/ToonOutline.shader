// Thin ink lines where depth or surface direction changes suddenly. Drawn over the whole screen by the Toon renderer.
Shader "BreakTheCliff/ToonOutline"
{
    Properties
    {
        _LineColor ("Line Color", Color) = (0.20,0.13,0.16,0.75)
        _Thickness ("Thickness at 1080p (px)", Range(0.5,3)) = 1.0
        _FadeStart ("Fade Start (m)", Float) = 10
        _FadeEnd ("Fade End (m)", Float) = 45
        _CreaseStrength ("Crease Lines", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            half4 _LineColor;
            float _Thickness, _FadeStart, _FadeEnd, _CreaseStrength;

            float Eye(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord, px = _Thickness * max(1, _ScreenParams.y / 1080) / _ScreenParams.xy;
                float d = Eye(uv);
                float2 o[4] = { float2(px.x, 0), float2(-px.x, 0), float2(0, px.y), float2(0, -px.y) };
                float e[4];
                float3 n = SampleSceneNormals(uv);
                float crease = 0, nearest = d;
                for (int k = 0; k < 4; k++)
                {
                    e[k] = Eye(uv + o[k]);
                    nearest = min(nearest, e[k]);
                    crease = max(crease, 1 - dot(n, SampleSceneNormals(uv + o[k])));
                }
                // 1/depth is linear across any flat surface, so this is zero on floors seen at a shallow angle.
                float bend = max(abs(1 / e[0] + 1 / e[1] - 2 / d), abs(1 / e[2] + 1 / e[3] - 2 / d)) * nearest;
                float outline = smoothstep(0.03, 0.08, bend);
                float lines = max(outline, smoothstep(0.25, 0.6, crease) * _CreaseStrength * (1 - smoothstep(4, 14, nearest)));
                lines *= 1 - smoothstep(_FadeStart, _FadeEnd, nearest);
                return half4(_LineColor.rgb, lines * _LineColor.a);
            }
            ENDHLSL
        }
    }
}
