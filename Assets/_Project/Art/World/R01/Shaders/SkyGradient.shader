Shader "CyberShooter/SkyGradient"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.18, 0.34, 0.60, 1)
        _HorizonColor ("Horizon Color", Color) = (0.78, 0.68, 0.54, 1)
        _GroundColor ("Ground Color", Color) = (0.35, 0.28, 0.22, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.92, 0.78, 1)
        _SunDirection ("Sun Direction", Vector) = (0.3, 0.7, 0.2, 1)
        _SunSize ("Sun Size", Range(0.0005, 0.1)) = 0.02
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _TopColor;
            fixed4 _HorizonColor;
            fixed4 _GroundColor;
            fixed4 _SunColor;
            float4 _SunDirection;
            float _SunSize;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;

                float t = saturate(h * 1.6);
                float3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(t, 0.75));

                // Debajo del horizonte: terreno lejano, no un vacio.
                color = lerp(_GroundColor.rgb, color, smoothstep(-0.06, 0.08, h));

                float sunDot = saturate(dot(dir, normalize(_SunDirection.xyz)));
                float glow = pow(sunDot, 24.0) * 0.18;
                float disk = smoothstep(1.0 - _SunSize, 1.0, sunDot);
                color += _SunColor.rgb * (glow + disk * 1.5);

                return fixed4(color, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
