// Floating motes that only show where the local torch beam passes through them.
Shader "GAPE/Dust"
{
    Properties { _Color ("Color", Color) = (1,0.95,0.85,1) _Gain ("Gain", Float) = 0.6 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color; float _Gain;
            float4 _GapeTorchPos, _GapeTorchDir; float _GapeTorchOn;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float lit : TEXCOORD1; float4 col : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.col = v.color;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 d = w - _GapeTorchPos.xyz; float L = max(length(d), 1e-3);
                float c = dot(d / L, normalize(_GapeTorchDir.xyz + 1e-5));
                o.lit = _GapeTorchOn * smoothstep(0.86, 0.97, c) * saturate(1 - L / 9) * saturate(L * 3);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv * 2 - 1; float r = saturate(1 - dot(p, p));
                float a = r * r * i.lit * _Gain * i.col.a;
                return fixed4(_Color.rgb * a, 1);
            }
            ENDCG
        }
    }
}
