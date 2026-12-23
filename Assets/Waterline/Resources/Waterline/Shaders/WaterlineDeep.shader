Shader "Waterline/Deep"
{
    Properties
    {
        _MainTex ("Deep Texture", 2D) = "white" {}
        _BgTex ("Surface Bg Texture", 2D) = "black" {}
        _BgSize ("Bg Size", Vector) = (25.6, 10.8, 0, 0)
        _BlendDepth ("Top Blend Depth", Float) = 2.4
        _TopColor ("Top Color", Color) = (0.002, 0.260, 0.490, 1)
        _BottomColor ("Bottom Color", Color) = (0.000, 0.055, 0.150, 1)
        _GlowColor ("Glow Color", Color) = (0.10, 0.30, 0.48, 1)
        _DepthTop ("Depth Top Y", Float) = -5.4
        _DepthRange ("Depth Range", Float) = 12
        _PlaneWidth ("Plane Width", Float) = 34
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BgTex;
            float4 _BgSize;
            float _BlendDepth;
            float _WaterY;
            float4 _TopColor;
            float4 _BottomColor;
            float4 _GlowColor;
            float _DepthTop;
            float _DepthRange;
            float _PlaneWidth;
            float _WTime;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float k = saturate((_DepthTop - i.wp.y) / max(_DepthRange, 0.01));
                float u = saturate(i.wp.x / max(_PlaneWidth, 0.01) + 0.5);
                float3 deepCol = tex2D(_MainTex, float2(u, 1.0 - k)).rgb;
                // 上段与海面底图同位置采样渐变，接缝左右亮度一致
                float2 bgUv = float2(i.wp.x / max(_BgSize.x, 0.01) + 0.5, i.wp.y / max(_BgSize.y, 0.01) + 0.5);
                float3 bgCol = tex2D(_BgTex, saturate(bgUv)).rgb;
                float wd = _WaterY - i.wp.y;
                if (wd > 0.0)
                {
                    float wk = saturate(wd / 5.4);
                    bgCol *= lerp(1.0, 0.90, wk * wk);
                    bgCol.r *= lerp(1.06, 0.98, wk);
                    bgCol.b *= lerp(0.99, 1.04, wk);
                }
                float below = max(0.0, _DepthTop - i.wp.y);
                float topBlend = 1.0 - smoothstep(0.0, max(_BlendDepth, 0.01), below);
                float3 col = lerp(deepCol, bgCol, topBlend);
                // 底段融入下潜遮罩
                col = lerp(col, _BottomColor.rgb, smoothstep(0.82, 1.0, k));
                // 深水弱焦散与上浮微光，向下衰减
                float2 q = float2(i.wp.x * 1.3, i.wp.y * 0.9);
                float w = sin(q.x * 5.0 + _WTime * 0.55 + sin(q.y * 6.0));
                w *= sin(q.y * 5.5 - _WTime * 0.45 + sin(q.x * 4.0 + 1.7));
                float ca = pow(saturate(w), 3.0) * exp(-k * 3.2);
                col += _GlowColor.rgb * ca * 0.16;
                float spark = frac(sin(dot(floor(i.wp.xy * float2(3.0, 1.5) + float2(0.0, -_WTime * 0.25)), float2(12.9898, 78.233))) * 43758.5453);
                col += lerp(_GlowColor.rgb, float3(1, 1, 1), 0.25) * smoothstep(0.992, 1.0, spark) * exp(-k * 2.0) * 0.30;
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
