// Nhân màu lên cảnh đã vẽ (bản đồ ánh sáng ngày/đêm).
Shader "MASGame/Multiply"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest Always
        Blend DstColor Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v { float4 p : POSITION; float2 uv : TEXCOORD0; fixed4 c : COLOR; };
            struct f { float4 p : SV_POSITION; float2 uv : TEXCOORD0; fixed4 c : COLOR; };
            f vert (v i) { f o; o.p = UnityObjectToClipPos(i.p); o.uv = i.uv; o.c = i.c; return o; }
            fixed4 frag (f i) : SV_Target { return fixed4(tex2D(_MainTex, i.uv).rgb * i.c.rgb, 1); }
            ENDCG
        }
    }
}
