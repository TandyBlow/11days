Shader "R1241/CloudShadow"
{
    Properties
    {
        _MainTex ("Cloud Alpha", 2D) = "white" {}
        _Color ("Shadow Tint", Color) = (0.10, 0.16, 0.14, 0.085)
        _Tiling ("Tiling", Vector) = (1.35, 1.35, 0, 0)
        _Offset ("Offset", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _Tiling;
            float4 _Offset;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float a = tex2D(_MainTex, i.uv * _Tiling.xy + _Offset.xy).a;
                return fixed4(_Color.rgb, a * _Color.a);
            }
            ENDCG
        }
    }
}
