Shader "AeroForge/RuntimeLit"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Surface Texture", 2D) = "white" {}
        _Metallic ("Metallic", Range(0, 1)) = 0.15
        _Glossiness ("Smoothness", Range(0, 1)) = 0.48
        _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _Metallic;
        half _Glossiness;
        fixed4 _EmissionColor;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutputStandard output)
        {
            fixed4 surface = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            output.Albedo = surface.rgb;
            output.Metallic = _Metallic;
            output.Smoothness = _Glossiness;
            output.Emission = _EmissionColor.rgb;
            output.Alpha = surface.a;
        }
        ENDCG
    }
    FallBack "Standard"
}
