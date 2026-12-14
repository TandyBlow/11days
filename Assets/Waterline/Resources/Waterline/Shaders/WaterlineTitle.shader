Shader "Waterline/Title"
{
    Properties
    {
        _MainTex ("Title", 2D) = "white" {}
        _Fade ("Fade", Range(0,1)) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off Lighting Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Fade;
            float4 _Tint;
            float _WTime;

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
                fixed4 c = tex2D(_MainTex, i.uv);
                float band = frac((i.uv.x * 0.85 + i.uv.y * 0.45) - _WTime * 0.045);
                float sheen = 1.0 - smoothstep(0.0, 0.06, abs(band - 0.5));
                float3 rgb = c.rgb * (1.0 + sheen * 0.22) + c.a * sheen * 0.10 * float3(0.70, 0.90, 1.0);
                rgb *= _Tint.rgb * _Fade;
                float a = c.a * _Tint.a * _Fade;
                return float4(rgb, a);
            }
            ENDCG
        }
    }
}
