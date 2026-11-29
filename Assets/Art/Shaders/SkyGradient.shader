// Sky behind every level: a vertical gradient from the horizon color up to the top color,
// drawn on a quad that the Backdrop keeps at the far end of the camera's view.
Shader "Inkventors/SkyGradient"
{
    Properties
    {
        _TopColor("Top", Color) = (0.45, 0.65, 0.9, 1)
        _HorizonColor("Horizon", Color) = (0.85, 0.9, 0.95, 1)
        _Horizon("Horizon Height (0-1 of the quad)", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" }

        Pass
        {
            Name "Sky"
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half _Horizon;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half t = smoothstep(_Horizon, 1.0h, input.uv.y);
                return half4(lerp(_HorizonColor.rgb, _TopColor.rgb, t), 1);
            }
            ENDHLSL
        }
    }
}
