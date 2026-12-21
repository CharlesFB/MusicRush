Shader "EndlessSubway/CurvedUnlit"
{
    Properties
    {
        [HDR] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _JellyShape ("Jelly Shape (x=height, y=vertical, z=horizontal, w=hinge)", Vector) = (0, 1, 1, 0.42)
        [HideInInspector] _JellyLean ("Jelly Lean (x=radians)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4x4 _JellyObjectToRoot;
                float4x4 _JellyRootToObject;
                float4 _JellyShape;
                float4 _JellyLean;
            CBUFFER_END

            // Set from EndlessSubwaySimulation every frame:
            // x = ahead bend (metres at 100 m) / 10000
            // y = side bend (metres at 10 m) / 100
            // z = 0, w = 0
            float4 _SubwayArcParams;
            float4 _SubwayFogColor;
            float4 _SubwayFogRange; // x = start depth, y = end depth

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float fogDepth : TEXCOORD0;
            };

            // Per-building vertex field, in the building root's local space. _JellyShape.x is the
            // building height; a non-positive height means "not a building" and skips the round trip.
            // All values come from a per-renderer MaterialPropertyBlock set by JellyBuildingView.
            float3 DeformJelly(float3 positionOS)
            {
                float height = _JellyShape.x;
                if (height <= 1.0e-4)
                {
                    return positionOS;
                }

                float verticalScale = _JellyShape.y;
                float horizontalScale = _JellyShape.z;
                float lean = _JellyLean.x;
                if (abs(verticalScale - 1.0) < 1.0e-5 &&
                    abs(horizontalScale - 1.0) < 1.0e-5 &&
                    abs(lean) < 1.0e-6)
                {
                    return positionOS;
                }

                float3 rootPosition = mul(_JellyObjectToRoot, float4(positionOS, 1.0)).xyz;

                // Squash about the foot (root y=0). Horizontal scaling is centred on the building
                // root, so every attached box, sphere and band widens together.
                float3 deformed = rootPosition * float3(horizontalScale, verticalScale, horizontalScale);

                // Above the hinge the slice angle grows towards the top. Rotating each height slice
                // around the centerline gives a soft head bend; vertices below the hinge stay put.
                float hinge = saturate(_JellyShape.w);
                float bendHeight = max(1.0e-4, (1.0 - hinge) * height);
                float u = saturate((rootPosition.y - hinge * height) / bendHeight);
                float weight = u * u * (3.0 - 2.0 * u);
                float angle = lean * weight;
                float pivotY = hinge * height * verticalScale;

                float cosine = cos(angle);
                float sine = sin(angle);
                float2 delta = deformed.xy - float2(0.0, pivotY);
                deformed.xy = float2(
                    delta.x * cosine - delta.y * sine,
                    delta.x * sine + delta.y * cosine) + float2(0.0, pivotY);

                return mul(_JellyRootToObject, float4(deformed, 1.0)).xyz;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;

                // CPU/logic space is a straight tunnel along +Z. Only this view-space position is bent.
                // Jelly is a building-local vertex field in world-invariant local space; it runs
                // before the camera-space arc, so the existing convex projection sees its result.
                float3 positionOS = DeformJelly(input.positionOS.xyz);
                float3 positionWS = TransformObjectToWorld(positionOS);
                float3 positionVS = TransformWorldToView(positionWS);

                float depth = max(0.0, -positionVS.z);
                float lateral = positionVS.x;

                // A quadratic in camera depth makes the centre line rise towards the horizon and then
                // peel downward into an arc. The lateral term makes the two outer lanes sit lower
                // than the centre lane, so the surface reads as a convex cap rather than a flat wedge.
                positionVS.y -= _SubwayArcParams.x * depth * depth
                              + _SubwayArcParams.y * lateral * lateral;

                output.positionCS = TransformWViewToHClip(positionVS);
                output.color = _BaseColor;
                output.fogDepth = depth;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float fog = saturate(
                    (input.fogDepth - _SubwayFogRange.x) /
                    max(1e-3, _SubwayFogRange.y - _SubwayFogRange.x));
                fog = fog * fog * (3.0 - 2.0 * fog);

                half3 color = lerp(input.color.rgb, _SubwayFogColor.rgb, fog);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
