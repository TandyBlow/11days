Shader "R123/Paving"
{
    Properties
    {
        _SurfaceTex ("Surface", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TileU ("Tiles X", Float) = 8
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
                float2 uv2 : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 grid : TEXCOORD1;
                float hard : TEXCOORD2;
            };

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
                o.hard = v.uv2.x;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 surf = tex2D(_SurfaceTex, i.grid / float2(_TileU, _TileV)).rgb;
                float a = 1.0;
                if (i.hard < 0.5)
                {
                    // 旧接缝网格沿用 uv 羽化
                    float lat = 1.0 - saturate(abs(i.uv.x));
                    a = smoothstep(0.0, 0.42, lat);
                    a *= smoothstep(0.0, 0.08, i.uv.y);
                    a *= smoothstep(1.0, 0.86, i.uv.y);
                }
                fixed4 c;
                c.rgb = surf * i.color.rgb;
                c.a = a * i.color.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
