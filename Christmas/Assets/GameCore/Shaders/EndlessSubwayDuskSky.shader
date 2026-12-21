Shader "EndlessSubway/DuskSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.025, 0.035, 0.11, 1)
        _GroundColor ("Below Horizon Color", Color) = (0.055, 0.03, 0.085, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.52, 0.35, 1)
        _SunDirection ("Sun Direction", Vector) = (-0.30, 0.13, 0.94, 0)
        _SunSize ("Sun Disc Threshold", Range(0.9, 1.0)) = 0.9977
        _SunGlow ("Sun Halo Power", Range(1, 512)) = 90
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            fixed4 _ZenithColor;
            fixed4 _GroundColor;
            fixed4 _SunColor;
            float4 _SunDirection;
            float _SunSize;
            float _SunGlow;

            // Written globally by EndlessSubwaySimulation. Sharing this exact value with the world
            // materials makes the violet fog at the end of the track merge into the sky horizon.
            float4 _SubwayFogColor;

            struct appdata_t
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            v2f Vert(appdata_t input)
            {
                v2f output;
                output.positionCS = UnityObjectToClipPos(input.vertex);
                output.direction = input.vertex.xyz;
                return output;
            }

            fixed4 Frag(v2f input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float up = direction.y;
                float3 horizon = _SubwayFogColor.rgb;

                float3 sky = lerp(horizon, _ZenithColor.rgb, pow(saturate(up * 1.25), 0.48));
                sky = lerp(sky, _GroundColor.rgb, saturate(-up * 4.0));

                float3 sunDirection = normalize(_SunDirection.xyz);
                float sunDot = dot(direction, sunDirection);
                float halo = pow(saturate(sunDot), _SunGlow);
                sky += _SunColor.rgb * halo * 0.30;

                float disc = smoothstep(_SunSize, _SunSize + 0.0015, sunDot);
                sky = lerp(sky, _SunColor.rgb, disc);

                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
}
