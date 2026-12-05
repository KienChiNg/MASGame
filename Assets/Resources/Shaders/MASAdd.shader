// Cộng sáng (quầng đèn, đèn xe, màn hình, vệt nắng).
Shader "MASGame/Add"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} [PerRendererData] _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Tint;
            struct v { float4 p : POSITION; float2 uv : TEXCOORD0; fixed4 c : COLOR; };
            struct f { float4 p : SV_POSITION; float2 uv : TEXCOORD0; fixed4 c : COLOR; };
            f vert (v i) { f o; o.p = UnityObjectToClipPos(i.p); o.uv = i.uv; o.c = i.c; return o; }
            fixed4 frag (f i) : SV_Target { return tex2D(_MainTex, i.uv) * i.c * _Tint; }
            ENDCG
        }
    }
}
