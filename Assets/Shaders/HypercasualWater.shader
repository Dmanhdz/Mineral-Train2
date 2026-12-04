Shader "Custom/HypercasualWater"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.1, 0.56, 1.0, 1)
        _CausticsColor("Caustics Color", Color) = (0.5, 0.85, 1.0, 1)
        _Speed("Speed", Float) = 0.5
        _Scale("Scale", Float) = 0.3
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
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS  : SV_POSITION;
                float3 worldPos     : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CausticsColor;
                float _Speed;
                float _Scale;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.worldPos = TransformObjectToWorld(input.positionOS.xyz);
                return output;
            }

            float2 random2(float2 p) {
                return frac(sin(float2(dot(p,float2(127.1,311.7)),dot(p,float2(269.5,183.3))))*43758.5453);
            }

            float voronoi(float2 x) {
                float2 n = floor(x);
                float2 f = frac(x);
                float res = 8.0;
                for(int j=-1; j<=1; j++)
                for(int i=-1; i<=1; i++) {
                    float2 b = float2(i, j);
                    float2 r = float2(b) - f + random2(n + b);
                    float d = dot(r,r);
                    res = min(res, d);
                }
                return res; 
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.worldPos.xz * _Scale;
                
                // Trôi theo thời gian
                uv.x += _Time.y * _Speed * 0.5;
                uv.y += _Time.y * _Speed * 0.3;
                
                // Lấy khoảng cách Voronoi (kết quả từ 0 -> ~0.5)
                float v = voronoi(uv);
                
                // Đảo ngược để tâm (distance=0) thì tối, rìa (distance=0.5) thì sáng tạo vân lưới!
                float caustics = smoothstep(0.05, 0.25, v);
                
                // Trộn thêm 1 lớp sóng sin nhẹ để làm méo mạng lưới
                float wave = sin(uv.x * 2.0 + _Time.y) * cos(uv.y * 2.0 + _Time.y);
                caustics += wave * 0.2;
                
                caustics = saturate(caustics);

                half4 col = lerp(_BaseColor, _CausticsColor, caustics);
                return col;
            }
            ENDHLSL
        }
    }
}
