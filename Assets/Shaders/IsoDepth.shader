Shader "Hidden/IsoDepth"
{
    Properties
    {
        _Near ("Near", Float) = 5.2
        _Far ("Far", Float) = 6.8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Near;
            float _Far;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float depth : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.depth = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float d = 1.0 - saturate((i.depth - _Near) / max(0.01, _Far - _Near)); // 近亮远暗
                return float4(d, d, d, 1);
            }
            ENDCG
        }
    }
}
