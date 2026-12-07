// Painted window panes with a warm night glow.
Shader "R40/NprGlass"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _GlowColor ("Glow Color", Color) = (1.0, 0.52, 0.16, 1)
        _Glow ("Glow", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest Always
        Cull Back
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _GlowColor;
            float _Glow;
            fixed4 _DayLightTint;
            float _DayLightingOn;
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                if (_DayLightingOn > 0.5) c.rgb *= _DayLightTint.rgb;
                c.rgb = lerp(c.rgb, _GlowColor.rgb, _Glow * 0.85);
                c.a = 1.0;
                return c;
            }
            ENDCG
        }
    }
}
