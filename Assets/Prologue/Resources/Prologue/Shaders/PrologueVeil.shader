Shader "ElevenDays/PrologueVeil" {
 Properties {
 _Progress("Coverage",Range(0,1))=0
 _Mode("0 Eyelids 1 Cloud",Float)=0
 _Aspect("Width over height",Float)=1.77778
 }
 SubShader {
 Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
 v2f vert(appdata_full v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;o.color=v.color;return o;}
 float _Progress,_Mode,_Aspect;
 float hash21(float2 p){
 float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
 q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
 float noise2(float2 p){
 float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
 return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),
 lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);}
 float4 frag(v2f i):SV_Target {
 float p=saturate(_Progress);
 float2 uv=i.uv;
 float2 d=uv-.5;
 float a;
 if(_Mode<.5){
 a=smoothstep(-.055,.055,abs(d.y)+.6*d.x*d.x-lerp(.72,-.07,p));
 return float4(.006,.014,.032,a*i.color.a);}
 float2 x=uv*float2(_Aspect,1)*3.4+float2(p*.3,-p);
 float n=.6*noise2(x)+.28*noise2(x*2.1)+.12*noise2(x*4.3);
 float h=uv.y+.46*(n-.5)+lerp(-1.38,.38,p);
 a=smoothstep(-.12,.12,h);
 float3 col=lerp(float3(.69,.84,.97),float3(.985,.995,1),saturate(n+.28+h));
 return float4(col,a*i.color.a);}
 ENDCG
 }
 }
}
