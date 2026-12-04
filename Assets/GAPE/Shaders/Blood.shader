// Blood droplets: opaque-looking dark red with a wet highlight, alpha-blended round billboards.
Shader "GAPE/Blood"
{
    Properties { _Color ("Color", Color) = (0.3,0.01,0.01,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color;
            float4 _GapeTorchPos; float _GapeTorchOn;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float lit : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.col = v.color;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.lit = 0.15 + _GapeTorchOn * saturate(1 - length(w - _GapeTorchPos.xyz) / 6);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv * 2 - 1; float r = dot(p, p); clip(1 - r);
                float spec = pow(saturate(1 - length(p - float2(-0.3, 0.35)) * 2.2), 4) * 0.6;
                return fixed4(i.col.rgb * i.lit + spec * i.lit, i.col.a);
            }
            ENDCG
        }
    }
}
