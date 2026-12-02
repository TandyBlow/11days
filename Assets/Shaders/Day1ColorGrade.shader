Shader "Hidden/Day1/ColorGrade"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Saturation ("Saturation", Range(0,1.5)) = 1.0
        _Contrast ("Contrast", Range(0.7,1.4)) = 1.0
        _Lift ("Lift", Range(0,0.15)) = 0.0
        _Gain ("Gain", Range(0.8,1.2)) = 1.0
        _GreenScale ("Green Scale", Range(0.7,1.1)) = 1.0
        _ShadowTint ("Shadow Tint", Color) = (1,1,1,1)
        _HighlightTint ("Highlight Tint", Color) = (1,1,1,1)
        _Vignette ("Vignette", Range(0,1)) = 0.2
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
            float _Saturation;
            float _Contrast;
            float _Lift;
            float _Gain;
            float _GreenScale;
            fixed4 _ShadowTint;
            fixed4 _HighlightTint;
            float _Vignette;

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));

                c.rgb = lerp(float3(lum, lum, lum), c.rgb, _Saturation);
                c.rgb = (c.rgb - 0.5) * _Contrast + 0.5;
                c.g *= _GreenScale;
                c.rgb *= _Gain;
                c.rgb += _Lift * (1.0 - c.rgb);

                float3 tint = lerp(_ShadowTint.rgb, _HighlightTint.rgb, saturate(lum));
                c.rgb *= tint;

                float2 d = i.uv - 0.5;
                float v = saturate(dot(d, d) * 2.6);
                c.rgb *= 1.0 - v * _Vignette;
                return c;
            }
            ENDCG
        }
    }
}
