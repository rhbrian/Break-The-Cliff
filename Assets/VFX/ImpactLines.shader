// Comic-style lines pointing at the center of the screen. Used on a full-screen UI image.
Shader "BreakTheCliff/ImpactLines"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Strength ("Strength", Range(0,1)) = 0
        _Seed ("Seed", Float) = 0
        _LineCount ("Line count", Float) = 90
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; float _Strength, _Seed, _LineCount;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float hash(float n) { return frac(sin(n * 12.9898 + _Seed * 78.233) * 43758.5453); }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                p.x *= _ScreenParams.x / _ScreenParams.y;
                float r = length(p);
                float a = (atan2(p.y, p.x) / 6.2831853 + 0.5) * _LineCount;
                float id = floor(a);
                float start = lerp(0.32, 0.62, hash(id)) + (1.0 - _Strength) * 0.25;
                float width = lerp(0.1, 0.45, hash(id + 31.0)) * saturate((r - start) * 2.5);
                float edge = abs(frac(a) - 0.5);
                float on = step(0.45, hash(id + 57.0)) * smoothstep(width, width * 0.6, edge) * step(start, r);
                return fixed4(_Color.rgb, on * _Strength * 0.85);
            }
            ENDCG
        }
    }
}
