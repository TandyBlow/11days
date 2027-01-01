Shader "R1237/WaterFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Size ("Size", Vector) = (430,54,0,0)
        _Fill ("Fill", Range(0,1)) = 0
        _ColA ("Shallow", Color) = (0.039,0.561,0.604,1)
        _ColB ("Deep", Color) = (0.027,0.353,0.4,1)
        _ColC ("Foam", Color) = (0.482,0.910,0.776,1)
        _Radius ("Radius", Float) = 21.5
        _Rim ("Rim", Float) = 5.5
        _EdgeInset ("Edge Inset", Float) = 14.5
        _Speed ("Flow Speed", Float) = 0.35
        _TimeU ("Unscaled Time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 p : TEXCOORD0;
            };

            fixed4 _Color;
            float4 _Size;
            float _Fill;
            fixed4 _ColA;
            fixed4 _ColB;
            fixed4 _ColC;
            float _Radius;
            float _Rim;
            float _EdgeInset;
            float _Speed;
            float _TimeU;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                // 界面网格顶点是画布坐标，用 UV 归一化到水槽尺寸
                o.p = v.uv * _Size.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.p;
                float2 hs = _Size.xy * 0.5;
                float2 ihs = max(hs - _Rim, float2(0.0, 0.0));
                float r = min(_Radius, ihs.y);
                float2 q = abs(p - hs) - (ihs - r);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
                float pill = 1.0 - smoothstep(-0.8, 0.8, d);

                float edge = lerp(_Rim + _EdgeInset, _Size.x - _Rim - _EdgeInset, _Fill);
                float head = 1.0 - smoothstep(edge - 0.75, edge + 0.75, p.x);
                float m = step(0.0005, _Fill) * head;
                m = lerp(m, 1.0, step(0.9995, _Fill));

                float t = _TimeU * _Speed;
                float innerH = max(1.0, _Size.y - _Rim * 2.0);
                float depth = saturate((p.y - _Rim) / innerH);
                float wave = sin(p.x * 0.085 + t * 2.1 + sin(p.y * 0.09 - t * 1.3) * 1.6);
                float wave2 = sin(p.x * 0.045 - t * 1.2 + p.y * 0.07);
                float shimmer = 0.5 + 0.5 * wave;
                fixed3 col = lerp(_ColB.rgb, _ColA.rgb, saturate(depth * 0.85 + shimmer * 0.25));
                col = lerp(col, _ColC.rgb, saturate(shimmer * 0.32 + wave2 * 0.12));
                float band = smoothstep(0.72, 1.0, sin(p.x * 0.06 + p.y * 0.11 + t * 1.4) * 0.5 + 0.5);
                col += _ColC.rgb * band * 0.22;

                float bub = 0.0;
                // 单位面积气泡减半：网格放大√2，气泡尺寸与上升速度不变
                for (int k = 0; k < 3; k++)
                {
                    float cell = (20.0 + k * 9.0) * 1.41421356;
                    float bs = 0.70710678;
                    float2 gg = float2(p.x, p.y - t * (5.0 + k * 3.0) * 1.41421356) / cell;
                    float2 ci = floor(gg);
                    float2 cf = frac(gg) - 0.5;
                    float h = frac(sin(dot(ci + k * 17.0, float2(127.1, 311.7))) * 43758.5453);
                    float2 ctr = (float2(frac(h * 13.1), frac(h * 29.3)) - 0.5) * 0.55;
                    float br = (0.10 + 0.13 * frac(h * 5.7)) * bs;
                    float dd = length(cf - ctr);
                    float ring = smoothstep(br + 0.07 * bs, br, dd) * smoothstep(br - 0.07 * bs, br, dd);
                    float core = 1.0 - smoothstep(br * 0.5, br * 0.5 + 0.06 * bs, dd);
                    bub = max(bub, max(ring * 0.75, core * 0.28));
                }

                fixed3 rgb = (col + _ColC.rgb * bub * 0.45) * i.color.rgb;
                return fixed4(rgb, pill * m * i.color.a);
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
