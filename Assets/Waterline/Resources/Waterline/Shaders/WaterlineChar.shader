Shader "Waterline/Char"
{
    Properties
    {
        _MainTex ("Character", 2D) = "white" {}
        _SwayAmp ("Sway Amp", Float) = 1
        _Fade ("Fade", Range(0,1)) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off Lighting Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _SwayAmp;
            float _Fade;
            float4 _Tint;
            float _WTime;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                float2 motion : TEXCOORD1;
                float2 phase : TEXCOORD2;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert (appdata_t v)
            {
                v2f o;
                float wh = v.color.r;
                float ws = v.color.g;
                float wl = v.color.b;
                float wb = v.motion.x;
                float wlean = v.motion.y;
                float phH = v.phase.x * 6.2831853;
                float phS = v.phase.y * 6.2831853;
                float t = _WTime;

                float breathe = sin(t * 1.366 + 0.35 * sin(t * 0.21)) * 0.030;
                float lean = sin(t * 0.748 + 0.4) * 0.055;

                float2 d = 0;
                // 发梢：慢摆 + 次频，相位按股分散
                d.x += (sin(t * 0.92 + phH * 1.37) * 0.72 + sin(t * 1.57 + phH * 0.61) * 0.28) * 0.105 * wh;
                d.y += (cos(t * 0.71 + phH * 1.11) * 0.40 + 0.10) * 0.058 * wh;
                // 裙摆：更慢，横向为主
                d.x += sin(t * 0.61 + phS * 1.2 + 1.1) * 0.082 * ws;
                d.y += (cos(t * 0.83 + phS * 0.8) * 0.50 + 0.12) * 0.036 * ws;
                // 腿脚：滞后，向脚端
                d.x += sin(t * 0.47 - phH * 0.4 - 0.6) * 0.060 * wl;
                d.y += cos(t * 0.53 - phS * 0.3 - 0.9) * 0.050 * wl;
                // 呼吸与上身慢摆
                d.y += breathe * wb;
                d.x += lean * wlean;

                v.vertex.x += d.x * _SwayAmp;
                v.vertex.y += d.y * _SwayAmp;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                c *= _Tint;
                c *= _Fade;
                return c;
            }
            ENDCG
        }
    }
}
