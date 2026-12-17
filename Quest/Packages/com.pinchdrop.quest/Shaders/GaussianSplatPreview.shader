Shader "PinchDrop/GaussianSplatPreview"
{
    Properties
    {
        _RevealProgress ("Reveal Progress", Range(0, 1)) = 1
        _GaussianSharpness ("Gaussian Sharpness", Range(1, 8)) = 3.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 corner : TEXCOORD0;
                float2 size : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 corner : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float _RevealProgress;
            float _GaussianSharpness;

            v2f vert(appdata input)
            {
                v2f output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(v2f, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 centerWorld = mul(unity_ObjectToWorld, input.vertex).xyz;
                float3 centerView = mul(UNITY_MATRIX_V, float4(centerWorld, 1.0)).xyz;
                float scaleX = length(float3(
                    unity_ObjectToWorld._m00,
                    unity_ObjectToWorld._m10,
                    unity_ObjectToWorld._m20));
                float scaleY = length(float3(
                    unity_ObjectToWorld._m01,
                    unity_ObjectToWorld._m11,
                    unity_ObjectToWorld._m21));
                centerView.xy += input.corner * input.size * float2(scaleX, scaleY);

                output.position = mul(UNITY_MATRIX_P, float4(centerView, 1.0));
                output.corner = input.corner;
                output.color = input.color;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float radiusSquared = dot(input.corner, input.corner);
                clip(1.0 - radiusSquared);
                float alpha = exp(-_GaussianSharpness * radiusSquared) * input.color.a * _RevealProgress;
                clip(alpha - 0.008);
                return fixed4(input.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
