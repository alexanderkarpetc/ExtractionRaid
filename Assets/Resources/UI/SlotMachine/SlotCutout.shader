Shader "Hidden/ExtractionRaid/SlotCutout"
{
    Properties { _MainTex ("Cabinet", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;

            half4 frag(v2f_img input) : SV_Target
            {
                // The unlit magenta camera clear is outside the cabinet's palette.
                half3 rgb = tex2D(_MainTex, input.uv).rgb;
                half key = min(rgb.r, rgb.b) - rgb.g;
                return key > 0.85h ? half4(0,0,0,0) : half4(rgb,1);
            }
            ENDHLSL
        }
    }
}