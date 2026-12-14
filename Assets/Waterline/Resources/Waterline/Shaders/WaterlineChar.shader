Shader "Waterline/Char"
{
    Properties
    {
        _MainTex ("Character", 2D) = "white" {}
        _SwayAmp ("Sway Amp", Float) = 0.09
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
                float w = saturate(v.color.r + v.color.g * 0.8);
                float ph = v.color.a * 6.2831853;
                float t = _WTime;
                float s1 = sin(t * 0.9 + ph);
                float s2 = sin(t * 1.53 + ph * 1.7);
                float dx = (s1 * 0.7 + s2 * 0.3) * _SwayAmp * w;
                float dy = (cos(t * 0.7 + ph * 0.8) * 0.35 + 0.15) * _SwayAmp * w * 0.55;
                v.vertex.x += dx;
                v.vertex.y += dy;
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
