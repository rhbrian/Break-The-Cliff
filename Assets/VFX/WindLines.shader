// Sheer bands of air: soft edges, with fine streaks running along them. See WindLines.cs.
Shader "BreakTheCliff/WindLines"
{
    Properties
    {
        _Glow ("Glow", Float) = 1.3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 x)
            {
                float2 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float across = 1.0 - abs(i.uv.y * 2.0 - 1.0);
                float edge = smoothstep(0.0, 0.8, across);
                // Long streaks: stretched along the band, and moving toward the hand or foot.
                float2 p = float2(i.uv.x * 3.0 + _Time.y * 4.0, i.uv.y * 6.0);
                float streaks = noise(p) * 0.65 + noise(p * float2(1.7, 2.3) + 17.0) * 0.35;
                // Thin air breaks up into wisps before it disappears.
                float a = i.color.a * edge * (0.12 + smoothstep(0.35, 0.85, streaks));
                return half4(i.color.rgb * _Glow, saturate(a));
            }
            ENDHLSL
        }
    }
}
