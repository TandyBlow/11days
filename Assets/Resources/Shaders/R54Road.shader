Shader "R54/Road"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MaskTex ("Mask (R surface)", 2D) = "black" {}
        _SurfaceTex ("Stone Surface", 2D) = "white" {}
        _TileU ("Tiles X", Float) = 5
        _TileV ("Tiles Y", Float) = 8
        _GridOrigin ("Grid Origin", Vector) = (-4.10, -12.422, 0, 0)
        _CellSize ("Cell Size", Float) = 0.2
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
                float2 grid : TEXCOORD1;
            };

            sampler2D _MainTex;
            sampler2D _MaskTex;
            sampler2D _SurfaceTex;
            fixed4 _Color;
            float _TileU;
            float _TileV;
            float4 _GridOrigin;
            float _CellSize;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                float lx = (w.x * 1.41421356 + w.y * 2.82842712) * 0.5;
                float ly = (w.y * 2.82842712 - w.x * 1.41421356) * 0.5;
                o.grid = (float2(lx, ly) - _GridOrigin.xy) / max(_CellSize, 0.0001);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 spr = tex2D(_MainTex, i.uv);
                float m = tex2D(_MaskTex, i.uv).r;
                fixed3 surf = tex2D(_SurfaceTex, i.grid / float2(_TileU, _TileV)).rgb;
                fixed4 c;
                c.rgb = lerp(spr.rgb, surf, saturate(m)) * i.color.rgb;
                c.a = spr.a * i.color.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
