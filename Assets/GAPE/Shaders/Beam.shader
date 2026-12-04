// The visible torch beam: an additive cone, bright along its axis, fading with distance and at its silhouette.
// Mesh: cone along +Z from 0 to 1 (scaled in the scene), UV.y = 0 at the lens, 1 at the far end.
Shader "GAPE/Beam"
{
    Properties { _Color ("Color", Color) = (1,0.94,0.85,1) _Alpha ("Level (set by script)", Float) = 1 _Base ("Strength", Float) = 0.09 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color; float _Alpha, _Base;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; float fog : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.n = UnityObjectToWorldNormal(v.normal); o.v = normalize(_WorldSpaceCameraPos - w);
                o.fog = exp(-length(_WorldSpaceCameraPos - w) * 0.08);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float edge = abs(dot(normalize(i.n), i.v));             // face-on parts of the cone are its middle
                float along = pow(saturate(1 - i.uv.y), 1.6);            // strong at the lens
                float a = _Base * _Alpha * edge * edge * along * i.fog;
                return fixed4(_Color.rgb * a, 1);
            }
            ENDCG
        }
    }
}
