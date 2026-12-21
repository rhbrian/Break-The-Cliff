// Painted sky: a clean gradient, a warm glow around the sun and soft-edged clouds in two tones.
Shader "BreakTheCliff/ToonSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.16,0.42,0.82,1)
        _Middle ("Middle", Color) = (0.42,0.72,0.95,1)
        _Horizon ("Horizon", Color) = (0.86,0.94,0.96,1)
        _CloudLight ("Cloud Light", Color) = (1,0.99,0.95,1)
        _CloudShade ("Cloud Shade", Color) = (0.70,0.80,0.94,1)
        _CloudAmount ("Cloud Amount", Range(0,1)) = 0.5
        _SunGlow ("Sun Glow", Color) = (1,0.90,0.68,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 _Top, _Middle, _Horizon, _CloudLight, _CloudShade, _SunGlow;
            float _CloudAmount;
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION) { Varyings o; o.positionCS = TransformObjectToHClip(positionOS.xyz); o.dir = positionOS.xyz; return o; }
            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            // Rounded puffs: a few big heaps whose edges are broken up by smaller bumps.
            float Cloud(float3 d)
            {
                float3 p = float3(d.x, d.y * 2.2, d.z) * 2.3 + float3(4.2, 0, 1.7 + _Time.x * 0.03);
                float heap = Noise(p) * 0.62 + Noise(p * 2.1 + 3) * 0.26;
                float puffs = abs(2 * Noise(p * 4.3) - 1) * 0.5 + abs(2 * Noise(p * 8.9 + 7) - 1) * 0.28 + abs(2 * Noise(p * 18.1) - 1) * 0.14;
                return heap + (0.45 - puffs) * 0.30;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = GetMainLight().direction;
                float h = saturate(d.y);
                half3 sky = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0, 0.22, h));
                sky = lerp(sky, _Top.rgb, smoothstep(0.15, 0.85, h));
                float s = saturate(dot(d, sun));
                sky += _SunGlow.rgb * (pow(s, 12) * 0.16 + pow(s, 90) * 0.35 + smoothstep(0.9988, 0.9992, s) * 1.5);
                float band = smoothstep(0.0, 0.10, d.y) * (1 - smoothstep(0.42, 0.85, d.y));
                float cut = lerp(1.0, 0.24, _CloudAmount * band);
                float c = Cloud(d);
                float mask = smoothstep(cut, cut + 0.018, c) * band;
                float lit = smoothstep(-0.03, 0.03, c - Cloud(normalize(d + (sun + float3(0, 0.8, 0)) * 0.05)));
                half3 cloud = lerp(_CloudShade.rgb, _CloudLight.rgb, lit);
                return half4(lerp(sky, cloud, mask * 0.95), 1);
            }
            ENDHLSL
        }
    }
}
