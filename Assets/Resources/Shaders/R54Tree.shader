Shader "R54/Tree"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SwayAmp ("Sway UV Amplitude", Float) = 0.0032
        _SwaySpeed ("Sway Speed", Float) = 1.1
        _RootV ("Root V", Float) = 0.16
        _CanopyV ("Canopy V", Float) = 0.56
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
                float3 world : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _SwayAmp;
            float _SwaySpeed;
            float _RootV;
            float _CanopyV;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float w = smoothstep(_RootV, _CanopyV, i.uv.y);
                float phase = dot(i.world.xy, float2(3.7, 2.9));
                float gust = 0.7 + 0.3 * sin(_Time.y * 0.21 + phase * 0.13);
                float sway = sin(_Time.y * _SwaySpeed + phase) + 0.35 * sin(_Time.y * 2.3 + phase * 1.7);
                float2 uv = i.uv;
                uv.x += w * _SwayAmp * sway * gust;
                uv.y += w * _SwayAmp * 0.35 * sin(_Time.y * _SwaySpeed * 1.4 + phase * 1.3) * gust;
                fixed4 c = tex2D(_MainTex, uv) * i.color;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
