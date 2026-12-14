Shader "Waterline/Bg"
{
    Properties
    {
        _MainTex ("Background", 2D) = "white" {}
        _FlowMask ("Flow Mask", 2D) = "black" {}
        _FlowPixels ("Flow Pixels", Float) = 7
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _FlowMask;
            float _FlowPixels;
            float _WTime;
            float _WaterY;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wp : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = _WTime;
                float3 m = tex2D(_FlowMask, i.uv).rgb;
                float2 texel = 1.0 / _MainTex_TexelSize.zw;

                float sx = sin(t * 0.55 + i.uv.y * 38.0) * 0.6 + sin(t * 0.83 - i.uv.x * 27.0) * 0.4;
                float sy = cos(t * 0.47 + i.uv.y * 21.0) * 0.55 + sin(t * 0.71 + i.uv.x * 33.0) * 0.45;
                float dx = sx * m.r
                         + (sin(t * 0.39 - i.uv.y * 24.0 + 1.7) * 0.7 + sin(t * 0.61 + i.uv.x * 41.0) * 0.3) * m.g
                         + sx * m.b * 0.5;
                float dy = sy * m.r * 0.72
                         + (cos(t * 0.33 + i.uv.x * 28.0) * 0.6 + cos(t * 0.53 - i.uv.y * 19.0) * 0.4) * m.g * 0.5
                         + sy * m.b * 0.3;

                float2 uv = i.uv + float2(dx, dy) * _FlowPixels * texel;
                float3 col = tex2D(_MainTex, uv).rgb;

                float depth = _WaterY - i.wp.y;
                if (depth > 0.0)
                {
                    float k = saturate(depth / 5.4);
                    col *= lerp(1.0, 0.90, k * k);
                    col.r *= lerp(1.06, 0.98, k);
                    col.b *= lerp(0.99, 1.04, k);
                }
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
