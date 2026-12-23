Shader "Waterline/Dive"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Alpha ("Alpha", Range(0,1)) = 0
        _Ripple ("Ripple", Range(0,1)) = 0.6
        _ColTop ("Top Color", Color) = (0.020, 0.115, 0.240, 1)
        _ColBottom ("Bottom Color", Color) = (0.002, 0.040, 0.110, 1)
        _GlowA ("Glow A", Color) = (0.10, 0.28, 0.44, 1)
        _GlowB ("Glow B", Color) = (0.16, 0.38, 0.55, 1)
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Alpha;
            float _Ripple;
            float _WTime;
            fixed4 _ColTop;
            fixed4 _ColBottom;
            fixed4 _GlowA;
            fixed4 _GlowB;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _WTime;
                float2 uv = i.uv;
                float3 col = lerp(_ColBottom.rgb, _ColTop.rgb, smoothstep(0.0, 1.0, uv.y));
                // 微弱水纹：缓慢上浮的焦散线，慢加载时保持画面呼吸
                float2 q = uv * float2(2.6, 1.35);
                float w = sin(q.x * 6.0 + t * 0.65 + sin(q.y * 7.5 + t * 0.45) * 1.6);
                w *= sin(q.y * 6.4 - t * 0.55 + sin(q.x * 5.2 - t * 0.3) * 1.3);
                float rip = pow(saturate(w), 3.0);
                float w2 = sin(q.x * 10.5 - t * 0.9 + q.y * 4.0);
                float rip2 = pow(saturate(w2 * sin(q.y * 9.0 + t * 0.6)), 4.0);
                col += _GlowA.rgb * rip * _Ripple * 0.42;
                col += _GlowB.rgb * rip2 * _Ripple * 0.16;
                // 顶部/底部柔暗角
                float2 c = (uv - 0.5) * float2(1.35, 1.0);
                float vig = saturate(1.0 - dot(c, c) * 0.9);
                col *= lerp(0.72, 1.08, vig);
                return float4(col * i.color.rgb, _Alpha * i.color.a);
            }
            ENDCG
        }
    }
}
