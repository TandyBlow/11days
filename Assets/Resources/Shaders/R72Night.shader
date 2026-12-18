Shader "Hidden/R72/Night"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Strength ("Strength", Float) = 1
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Strength;
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                float3 night = lerp(float3(lum, lum, lum), c.rgb, 0.74);
                night *= float3(0.56, 0.65, 0.92);
                night += float3(0.012, 0.020, 0.055);
                float2 d = i.uv - 0.5;
                float vig = saturate(dot(d, d) * 2.2);
                night *= 1.0 - vig * 0.30;
                c.rgb = lerp(c.rgb, night, saturate(_Strength));
                return c;
            }
            ENDCG
        }
    }
}
