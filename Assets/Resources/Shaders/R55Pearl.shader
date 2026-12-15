Shader "R55/Pearl"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PearlTintAmount ("Pearl Tint Amount", Float) = 0.35
        _PearlGlow ("Pearl Glow", Float) = 0.25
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
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _R55PearlColor;
            float _PearlTintAmount;
            float _PearlGlow;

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
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                fixed3 col = _R55PearlColor.rgb;
                float pulse = 0.82 + 0.18 * sin(_Time.y * 1.15);
                c.rgb = lerp(c.rgb, c.rgb * col * 1.35 + col * 0.16, _PearlTintAmount);
                c.rgb += col * (_PearlGlow * pulse * 0.30) * c.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
