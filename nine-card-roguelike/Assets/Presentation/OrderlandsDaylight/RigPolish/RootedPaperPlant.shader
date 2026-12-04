Shader "Qiling/Rooted Paper Plant"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _TipBend ("Tip travel", Float) = 0
        _RootHeight ("Root UV height", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _TipBend, _RootHeight;

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Pixel Vert(Vertex input)
            {
                Pixel output;
                float aboveRoot = saturate((input.uv.y - _RootHeight) / max(.01, 1 - _RootHeight));
                input.position.x += _TipBend * aboveRoot * aboveRoot;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                return output;
            }

            fixed4 Frag(Pixel input) : SV_Target { return tex2D(_MainTex, input.uv); }
            ENDCG
        }
    }
}
