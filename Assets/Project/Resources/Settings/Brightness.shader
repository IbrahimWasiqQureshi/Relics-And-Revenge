Shader "Hidden/Relics/Brightness"
{
    Properties { _MainTex ("Tex", 2D) = "white" {} _Gamma ("Gamma", Float) = 1 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Gamma;
            fixed4 frag (v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                c.rgb = pow(saturate(c.rgb), _Gamma);
                return c;
            }
            ENDCG
        }
    }
}
