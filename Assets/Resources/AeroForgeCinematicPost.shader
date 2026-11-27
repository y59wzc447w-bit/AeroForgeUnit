Shader "Hidden/AeroForge/CinematicPost"
{
    Properties { _MainTex ("Source", 2D) = "white" {} _BloomTex ("Bloom", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex; sampler2D _BloomTex; float4 _MainTex_TexelSize;
        float _BloomThreshold, _BloomIntensity, _Contrast, _Saturation, _Vignette;
        fixed4 fragBright(v2f_img i) : SV_Target
        {
            float2 d = _MainTex_TexelSize.xy * 2.0;
            float3 c = tex2D(_MainTex, i.uv).rgb * 0.4;
            c += tex2D(_MainTex, i.uv + float2(d.x, 0)).rgb * 0.15;
            c += tex2D(_MainTex, i.uv - float2(d.x, 0)).rgb * 0.15;
            c += tex2D(_MainTex, i.uv + float2(0, d.y)).rgb * 0.15;
            c += tex2D(_MainTex, i.uv - float2(0, d.y)).rgb * 0.15;
            float l = max(c.r, max(c.g, c.b));
            return fixed4(c * saturate((l - _BloomThreshold) / max(0.0001, l)), 1);
        }
        fixed4 fragComposite(v2f_img i) : SV_Target
        {
            float3 c = tex2D(_MainTex, i.uv).rgb + tex2D(_BloomTex, i.uv).rgb * _BloomIntensity;
            c = (c - 0.5) * _Contrast + 0.5;
            float l = dot(c, float3(0.2126, 0.7152, 0.0722));
            c = lerp(l.xxx, c, _Saturation);
            float2 p = i.uv - 0.5;
            float v = 1.0 - _Vignette * smoothstep(0.25, 0.86, dot(p, p) * 2.0);
            return fixed4(saturate(c * v), 1);
        }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBright
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragComposite
        ENDCG }
    }
    Fallback Off
}
