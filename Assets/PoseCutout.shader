Shader "Custom/PoseCutout"
{
    Properties
    {
        _MainTex            ("Pose Image", 2D) = "white" {}
        _Threshold          ("Figure Threshold", Range(0,1)) = 0.2
        _SilhouetteOpacity  ("Silhouette Opacity", Range(0,1)) = 0.6
        _Alpha              ("Alpha", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Threshold;
            float _SilhouetteOpacity;
            float _Alpha;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f     { float4 pos    : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv  = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));

                // 1 = fon (parlaq), 0 = silüet (qara)
                float isBg = step(_Threshold, lum);

                // Fon: öz rəngi, tam görünən.
                // Silüet: qara, _SilhouetteOpacity qədər görünən (qalan hissə arxadakı tunel).
                fixed3 col = lerp(fixed3(0, 0, 0), c.rgb, isBg);
                float a    = lerp(_SilhouetteOpacity, 1.0, isBg) * _Alpha;

                return fixed4(col, a);
            }
            ENDCG
        }
    }
}