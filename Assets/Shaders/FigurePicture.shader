// The HIXZ figure in the Escape menu. He is drawn in a picture of his own with his own light, so he looks the same by day and
// by night. The light from behind draws a thin soft edge around him, so black can be seen in the dark too.
Shader "Trailhead/Figure Picture"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Edge ("Lighter Edge", Range(0, 0.5)) = 0.1
        _Key ("Light", Color) = (0.86, 0.84, 0.8, 1)
        _KeyWay ("Where It Comes From", Vector) = (-0.55, 0.65, 0.75, 0)
        _Sky ("From Above", Color) = (0.5, 0.53, 0.58, 1)
        _Ground ("From Below", Color) = (0.3, 0.28, 0.27, 1)
    }
    SubShader
    {
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _BaseColor, _Key, _KeyWay, _Sky, _Ground;
            half _Edge;
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; };
            Varyings vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.position = mul(UNITY_MATRIX_VP, mul(unity_ObjectToWorld, position));
                o.normal = mul((float3x3)unity_ObjectToWorld, normal);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 light = lerp(_Ground.rgb, _Sky.rgb, n.y * 0.5 + 0.5) + _Key.rgb * saturate(dot(n, normalize(_KeyWay.xyz)) * 0.8 + 0.2);
                half facing = saturate(n.z); // he is seen straight from the front
                half edge = pow(1 - facing, 3.5) * 1.8 * (0.55 + 0.45 * saturate(n.y + 0.4));
                return half4(saturate(_BaseColor.rgb * min(light, 1) * (0.86 + 0.14 * facing) + _Edge * edge * half3(0.9, 0.95, 1)), 1);
            }
            ENDCG
        }
    }
}
