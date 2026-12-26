// The open backpack and the things on it. They are drawn by BackpackView in a picture of their own, with their own
// light, so nothing from the world can cut through them, and fog, rain and darkness don't reach them.
Shader "Trailhead/BagItem"
{
    Properties
    {
        _MainTex ("Colors", 2D) = "white" {}
    }
    SubShader
    {
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_ST;
        half4 _Tint;
        half _Shade;                                    // darker deep inside the bag
        float4x4 _BagShadowMatrix;
        float3 _BagKey;                                 // the way to the light
        half3 _BagKeyColor, _BagSky, _BagGround, _BagFill;
        float4 _BagShadowSize;
        ENDCG

        Pass
        {
            Name "Color"
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            UNITY_DECLARE_SHADOWMAP(_BagShadow);

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 shadow : TEXCOORD2; };

            Varyings vert(appdata_base v)
            {
                Varyings o;
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                o.position = mul(UNITY_MATRIX_VP, world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.shadow = mul(_BagShadowMatrix, float4(world.xyz + o.normal * 0.006, 1)).xyz;
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half shadow = 0;
                [unroll] for (int x = -1; x <= 1; x++)
                    [unroll] for (int y = -1; y <= 1; y++)
                        shadow += UNITY_SAMPLE_SHADOW(_BagShadow, float3(i.shadow.xy + float2(x, y) * _BagShadowSize.x * 1.3, i.shadow.z));
                shadow /= 9;

                half3 light = lerp(_BagGround, _BagSky, n.y * 0.5 + 0.5);
                light += _BagKeyColor * (saturate(dot(n, _BagKey)) * shadow);
                light += _BagFill * saturate(dot(n, normalize(float3(-_BagKey.x, 0.15, _BagKey.z))));
                return half4(saturate(tex2D(_MainTex, i.uv).rgb * _Tint.rgb * light * _Shade), 1);
            }
            ENDCG
        }

        Pass
        {
            Name "Shadow"
            Cull Back
            ColorMask 0
            Offset 1.5, 1.5
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return mul(UNITY_MATRIX_VP, mul(unity_ObjectToWorld, v)); }
            half4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
