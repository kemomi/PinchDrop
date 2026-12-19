Shader "PinchDrop/GaussianSplatPreview"
{
    Properties
    {
        _Photo ("Gallery detail", 2D) = "white" {}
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
                float3 size : TEXCOORD1;
                float4 rotation : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 corner : TEXCOORD0;
                fixed4 color : COLOR;
                float3 photo : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _Photo;
            float2 _PhotoSpan;
            float _RevealProgress;
            float _GaussianSharpness;

            float2 projectAxis(float3 axis, float4 q, float3 view)
            {
                axis += 2.0 * cross(q.xyz, cross(q.xyz,axis) + q.w*axis);
                float3 a = mul((float3x3)UNITY_MATRIX_MV,axis);
                return a.xy - view.xy * (a.z / min(view.z,-0.01));
            }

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
                if (input.size.z > 0)
                {
                    // Project R diag(sigma^2) R^T with the per-eye perspective Jacobian.
                    float2 a = projectAxis(float3(input.size.x,0,0),input.rotation,centerView);
                    float2 b = projectAxis(float3(0,input.size.y,0),input.rotation,centerView);
                    float2 c = projectAxis(float3(0,0,input.size.z),input.rotation,centerView);
                    float2 diag = a*a+b*b+c*c+1e-8;
                    float xy = a.x*a.y+b.x*b.y+c.x*c.y;
                    float l00 = sqrt(diag.x), l10 = xy/l00;
                    float l11 = sqrt(max(diag.y-l10*l10,1e-8));
                    float2 offset = sqrt(2.0*_GaussianSharpness) *
                        float2(l00*input.corner.x, l10*input.corner.x+l11*input.corner.y);
                    centerView.xy += offset;
                    if (input.uv.x > 0)
                    {
                        // Convert the per-eye footprint back into source camera coordinates.
                        float3 local = mul(float3(offset,0),(float3x3)UNITY_MATRIX_MV)/max(1e-6,scaleX*scaleX);
                        float z = max(0.1,input.vertex.z+1.65);
                        output.photo = float3(input.uv + (local.xy - input.vertex.xy*local.z/z)*_PhotoSpan/z,1);
                    }
                }
                else centerView.xy += input.corner * input.size.xy * float2(scaleX, scaleY);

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
                fixed3 rgb = input.color.rgb;
                if (input.photo.z > 0.5)
                    rgb = lerp(rgb,tex2D(_Photo,saturate(input.photo.xy)).rgb,0.92);
                return fixed4(rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
