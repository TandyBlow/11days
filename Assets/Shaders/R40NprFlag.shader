// Two-colour cloth with a screen-plane flutter (view is baked, so x/y sway reads).
Shader "R40/NprFlag"
{
    Properties
    {
        _ColorA ("Stripe A", Color) = (0.16, 0.40, 0.38, 1)
        _ColorB ("Stripe B", Color) = (0.93, 0.84, 0.66, 1)
        _PoleX ("Pole X", Float) = 0
        _FlagWidth ("Flag Width", Float) = 0.15
        _Amp ("Amplitude", Float) = 0.02
        _Speed ("Speed", Float) = 3.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            fixed4 _ColorA;
            fixed4 _ColorB;
            float _PoleX;
            float _FlagWidth;
            float _Amp;
            float _Speed;
            fixed4 _DayLightTint;
            float _DayLightingOn;
            v2f vert (appdata v)
            {
                v2f o;
                float w = saturate((v.vertex.x - _PoleX) / max(0.0001, _FlagWidth));
                float ph = _Time.y * _Speed + (v.vertex.x - _PoleX) * 26.0;
                v.vertex.y += sin(ph) * _Amp * w;
                v.vertex.z += cos(ph * 0.8) * _Amp * 0.4 * w;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float stripe = step(0.5, frac(i.uv.y * 3.0));
                fixed4 c = lerp(_ColorB, _ColorA, stripe);
                if (_DayLightingOn > 0.5) c.rgb *= _DayLightTint.rgb;
                c.a = 1.0;
                return c;
            }
            ENDCG
        }
    }
}
