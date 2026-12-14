Shader "Waterline/Deep"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.002, 0.260, 0.490, 1)
        _BottomColor ("Bottom Color", Color) = (0.000, 0.055, 0.150, 1)
        _DepthTop ("Depth Top Y", Float) = -5.4
        _DepthRange ("Depth Range", Float) = 12
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _TopColor;
            float4 _BottomColor;
            float _DepthTop;
            float _DepthRange;
            float _WTime;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float k = saturate((_DepthTop - i.wp.y) / _DepthRange);
                float3 col = lerp(_TopColor.rgb, _BottomColor.rgb, sqrt(k));
                // 深水弱焦散与上浮微光，向下衰减
                float2 q = float2(i.wp.x * 1.3, i.wp.y * 0.9);
                float w = sin(q.x * 5.0 + _WTime * 0.55 + sin(q.y * 6.0));
                w *= sin(q.y * 5.5 - _WTime * 0.45 + sin(q.x * 4.0 + 1.7));
                float ca = pow(saturate(w), 3.0) * exp(-k * 3.2);
                col += float3(0.10, 0.30, 0.48) * ca * 0.22;
                // 稀疏上浮小光点
                float spark = frac(sin(dot(floor(i.wp.xy * float2(3.0, 1.5) + float2(0.0, -_WTime * 0.25)), float2(12.9898, 78.233))) * 43758.5453);
                col += float3(0.35, 0.60, 0.78) * smoothstep(0.992, 1.0, spark) * exp(-k * 2.0) * 0.35;
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
