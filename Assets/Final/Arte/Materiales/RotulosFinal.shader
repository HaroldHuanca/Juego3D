Shader "Final/Rotulos del turno"
{
    Properties
    {
        _MainTex ("Atlas del texto", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Entrada
            {
                float4 posicion : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Interpolados
            {
                float4 posicion : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;

            Interpolados Vert(Entrada v)
            {
                Interpolados salida;
                salida.posicion = UnityObjectToClipPos(v.posicion);
                salida.uv = v.uv;
                salida.color = v.color;
                return salida;
            }

            fixed4 Frag(Interpolados i) : SV_Target
            {
                return fixed4(i.color.rgb, i.color.a * tex2D(_MainTex, i.uv).a);
            }
            ENDCG
        }
    }
}
