Shader "Lumen/Sea Surface"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Glow ("Emission", Range(0,2)) = 0
        _Marine ("Mineral detail", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color;
            half _Glow, _Marine;
            float3 _LumenEye, _LumenForward;
            struct attributes { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };
            varyings vert(attributes v)
            {
                varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 normal = normalize(i.normal);
                half light = 0.39 + 0.46 * saturate(dot(normal, half3(-0.4,0.84,-0.36)));
                float mineral = sin(i.world.x*2.7 + sin(i.world.z*2.1)*1.5 + i.world.y*2.4) * sin(i.world.z*2.9 + i.world.y*.6);
                half ripple = pow(saturate(0.55 + 0.45*sin(i.world.x*.63 + i.world.z*.79 + sin(i.world.z*.9 - i.world.x*.66 + _Time.y*.6))), 8);
                float3 beam = i.world - _LumenEye;
                float distanceToLamp = max(length(beam), .02);
                half spot = smoothstep(.58,.93,dot(beam/distanceToLamp, _LumenForward)) * saturate(1-distanceToLamp/42);
                half3 diffuse = _Color.rgb * (light + _Marine*(mineral*.11 + ripple*.36) + spot*.36);
                fixed4 result = fixed4(diffuse + _Color.rgb*_Glow, 1);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
