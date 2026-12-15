Shader "R55/WaterPool"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Flow ("Flow", Float) = 1
        _PearlTint ("Pearl Tint", Color) = (0.42, 0.85, 1, 1)
        _PearlGlow ("Pearl Glow", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }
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
                float2 world : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Flow;
            fixed4 _PearlTint;
            float _PearlGlow;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _Flow;
                float2 r1 = float2(sin(i.world.x * 7.3 + t * 0.8), cos(i.world.y * 9.1 + t * 0.6)) * 0.0017;
                float2 r2 = float2(sin(i.world.x * 13.7 - t * 1.1), cos(i.world.x * 11.3 + t * 0.9)) * 0.0011;
                fixed4 c0 = tex2D(_MainTex, i.uv);
                fixed4 c1 = tex2D(_MainTex, i.uv + r1);
                fixed4 c2 = tex2D(_MainTex, i.uv + r2);
                float shimmer = 0.5 + 0.5 * sin(i.world.x * 6.7 + i.world.y * 8.3 - t * 1.6);
                fixed4 c = c0;
                c.rgb = lerp(c.rgb, (c1.rgb + c2.rgb) * 0.5, 0.20 + 0.14 * shimmer);
                c.rgb += c.rgb * (0.07 * (shimmer - 0.35));
                c.rgb = lerp(c.rgb, c.rgb * _PearlTint.rgb * 1.25, _PearlGlow * 0.35);
                return c * i.color;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
