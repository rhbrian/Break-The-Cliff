// Deep blue sky with long, brushed clouds that drift slowly.
Shader "Skybox/Brushed Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.10, 0.31, 0.66, 1)
        _Middle ("Middle", Color) = (0.29, 0.58, 0.90, 1)
        _Horizon ("Horizon", Color) = (0.74, 0.87, 0.96, 1)
        _Cloud ("Clouds", Color) = (1, 1, 1, 1)
        _Shade ("Cloud shade", Color) = (0.72, 0.82, 0.93, 1)
        _Coverage ("Cloud coverage", Range(0, 1)) = 0.45
        _Stretch ("Cloud stretch", Range(1, 8)) = 3.6
        _Scale ("Cloud scale", Range(0.2, 4)) = 1.1
        _Direction ("Cloud direction (degrees)", Range(0, 360)) = 35
        _Drift ("Drift speed", Range(0, 0.1)) = 0.006
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Top, _Middle, _Horizon, _Cloud, _Shade;
            float _Coverage, _Stretch, _Scale, _Direction, _Drift;

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            float fbm(float2 p)
            {
                float sum = 0, size = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    sum += noise(p) * size;
                    p = p * 2.03 + 17.1;
                    size *= 0.5;
                }
                return sum;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float up = max(d.y, 0);
                half3 sky = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0, 0.22, up));
                sky = lerp(sky, _Top.rgb, smoothstep(0.15, 0.8, up));

                // Lay the clouds on a flat layer above, so they run together towards the horizon.
                float2 p = d.xz / (up + 0.14) * _Scale + _Time.y * _Drift;
                float s, c;
                sincos(radians(_Direction), s, c);
                p = float2(c * p.x + s * p.y, (c * p.y - s * p.x) * _Stretch);
                p.y += (fbm(p * 0.35 + 5) - 0.5) * 3; // sweeps, like brush strokes
                float amount = fbm(p);
                float edge = lerp(0.72, 0.32, _Coverage);
                float cloud = smoothstep(edge, edge + 0.16, amount) * smoothstep(0.02, 0.16, up);
                half3 color = lerp(_Shade.rgb, _Cloud.rgb, smoothstep(edge + 0.02, edge + 0.2, amount));
                return half4(lerp(sky, color, cloud), 1);
            }
            ENDHLSL
        }
    }
}
