Shader "Custom/HypercasualLand"
{
    Properties
    {
        _TopColor("Top Color", Color) = (0.95, 0.8, 0.5, 1) // Màu cát vàng
        _SideColor("Side Color", Color) = (0.7, 0.45, 0.2, 1) // Màu đất nâu
        _Threshold("Blend Threshold", Range(0, 1)) = 0.5
        _Smoothness("Blend Smoothness", Range(0, 0.5)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "Unlit"
            
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS  : SV_POSITION;
                float3 worldNormal  : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _SideColor;
                float _Threshold;
                float _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.worldNormal = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Tính góc hướng lên trên (Dot product với trục Y)
                float upVectorDot = dot(normalize(input.worldNormal), float3(0, 1, 0));
                
                // Chuyển đổi mượt mà giữa màu mặt bên và màu mặt trên
                float blend = smoothstep(_Threshold - _Smoothness, _Threshold + _Smoothness, upVectorDot);
                
                half4 col = lerp(_SideColor, _TopColor, blend);
                return col;
            }
            ENDHLSL
        }
    }
}
