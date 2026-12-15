Shader "R55/WaterStream"
{
    Properties
    {
        _MainTex ("Strip", 2D) = "white" {}
        _Color ("Color", Color) = (0.86, 0.96, 1, 1)
        _Speed ("Scroll Speed", Float) = 1.4
        _AlongScale ("Along Scale", Float) = 2.0
        _AcrossTiling ("Across Tiling", Float) = 1.0
        _Wobble ("Wobble", Float) = 0.015
        _Alpha ("Alpha", Float) = 0.85
        _EdgeFade ("Edge Fade", Float) = 0.22
        _EndFade ("End Fade", Float) = 0.12
        _Flow ("Flow", Float) = 1
        _SwapUV ("Swap UV", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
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
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Speed;
            float _AlongScale;
            float _AcrossTiling;
            float _Wobble;
            float _Alpha;
            float _EdgeFade;
            float _EndFade;
            float _Flow;
            float _SwapUV;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float u = i.uv.x;
                float v = i.uv.y;
                float t = _Time.y * _Speed * _Flow;
                float wob = sin(v * _AlongScale * 2.2 + t * 2.1 + u * 3.7) * _Wobble;
                float2 uvA = float2((u + wob) * _AcrossTiling, v * _AlongScale - t);
                float2 uvB = float2(v * _AlongScale - t, (u + wob) * _AcrossTiling);
                float2 uv = lerp(uvA, uvB, step(0.5, _SwapUV));
                fixed4 a = tex2D(_MainTex, uv);
                fixed4 b = tex2D(_MainTex, uv + float2(0.37, 0.19));
                fixed4 tex = lerp(a, b, 0.35);
                float edge = smoothstep(0.0, _EdgeFade, u) * smoothstep(1.0, 1.0 - _EdgeFade, u);
                float ends = smoothstep(0.0, _EndFade, v) * smoothstep(1.0, 1.0 - _EndFade, v);
                float alpha = tex.a * edge * ends * _Alpha;
                fixed3 col = lerp(fixed3(1.0, 1.0, 1.0), tex.rgb, 0.25) * i.color.rgb;
                return fixed4(col, alpha * i.color.a);
            }
            ENDCG
        }
    }
    FallBack Off
}
