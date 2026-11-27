Shader "Skybox/AeroForgeGradient"
{
    Properties
    {
        _TopColor ("Sky", Color) = (0.19, 0.42, 0.70, 1)
        _HorizonColor ("Horizon", Color) = (0.72, 0.82, 0.91, 1)
        _BottomColor ("Below Horizon", Color) = (0.25, 0.31, 0.36, 1)
        _SunColor ("Sun Glow", Color) = (1, 0.78, 0.52, 1)
        _SunDirection ("Sun Direction", Vector) = (0.2, 0.7, 0.5, 0)
        _SunIntensity ("Sun Intensity", Range(0, 3)) = 1.25
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _TopColor, _HorizonColor, _BottomColor, _SunColor, _SunDirection;
            float _SunIntensity;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 vertex : SV_POSITION; float3 direction : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex);
                o.vertex.z = o.vertex.w * UNITY_RAW_FAR_CLIP_VALUE;
                o.direction = v.vertex.xyz; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float h = d.y;
                float3 c = lerp(_HorizonColor.rgb, _TopColor.rgb, smoothstep(-0.18, 0.78, h));
                c = lerp(c, _BottomColor.rgb, saturate((-h - 0.02) * 2.6));
                float s = saturate(dot(d, normalize(_SunDirection.xyz)));
                c += _SunColor.rgb * (pow(s, 900.0) * _SunIntensity + pow(s, 20.0) * 0.072);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
