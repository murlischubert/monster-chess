// SPDX-License-Identifier: AGPL-3.0-only
// Weicher Comic-Look für Monster und Brett (eigener Shader).
Shader "MonsterChess/Toon"
{
    Properties
    {
        _Color ("Farbe", Color) = (1,1,1,1)
        _MainTex ("Textur", 2D) = "white" {}
        _TexStrength ("Texturanteil", Range(0,1)) = 0
        _TexBoost ("Texturhelligkeit", Range(0,3)) = 1
        _Emission ("Leuchten", Color) = (0,0,0,0)
        _RimColor ("Randlicht", Color) = (1,1,1,0.35)
        _Gloss ("Glanz", Range(0,1)) = 0.35
        _Flash ("Blitz", Range(0,1)) = 0
        _FlashColor ("Blitzfarbe", Color) = (1,1,1,1)
        _Outline ("Umriss", Float) = 0
        _OutlineColor ("Umrissfarbe", Color) = (0.16,0.09,0.16,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        // Comic-Umriss: Rückseiten leicht nach außen geschoben (konstante Breite am Bildschirm)
        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="Always" }
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Outline;
            float _OutlineScale; // global: 1 auf dem Brett, dicker im Monster-Album
            fixed4 _OutlineColor;
            half _Flash;
            fixed4 _FlashColor;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 vn = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                float2 off = TransformViewToProjection(vn.xy);
                float len = length(off);
                off = len > 1e-5 ? off / len : float2(0, 0);
                off.x *= _ScreenParams.y / _ScreenParams.x;
                o.pos.xy += off * _Outline * _OutlineScale * o.pos.w * 2.0;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                return lerp(_OutlineColor, _FlashColor, _Flash * 0.5);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface surf Toon fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _TexStrength;
        half _TexBoost;
        fixed4 _Emission;
        fixed4 _RimColor;
        half _Gloss;
        half _Flash;
        fixed4 _FlashColor;
        half _StickerMode; // global: 0 auf dem Brett, 1 = flacher Sticker-Look im Monster-Album

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
        };

        half4 LightingToon (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            half wrap = saturate(ndl * 0.5 + 0.5);
            half ramp = lerp(0.55, 1.0, smoothstep(0.38, 0.62, wrap));
            half shadow = lerp(0.62, 1.0, atten);
            half3 h = normalize(lightDir + viewDir);
            half spec = pow(saturate(dot(s.Normal, h)), 40.0);
            spec = smoothstep(0.45, 0.55, spec) * s.Gloss * 0.6;
            half4 c;
            c.rgb = (s.Albedo * ramp * shadow + spec * shadow) * _LightColor0.rgb;
            // Sticker: fast flache Farbe (Umgebungslicht kommt noch dazu), kein Glanz
            half3 flat = s.Albedo * _LightColor0.rgb * (0.4 + 0.1 * smoothstep(0.38, 0.62, wrap));
            c.rgb = lerp(c.rgb, flat, _StickerMode);
            c.a = s.Alpha;
            return c;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            fixed3 col = _Color.rgb * lerp(fixed3(1,1,1), saturate(tex.rgb * _TexBoost), _TexStrength);
            o.Albedo = lerp(col, _FlashColor.rgb, _Flash * 0.7);
            half rim = 1.0 - saturate(dot(normalize(IN.viewDir), o.Normal));
            o.Emission = _Emission.rgb + _RimColor.rgb * pow(rim, 3.0) * _RimColor.a * (1.0 - _StickerMode) + _FlashColor.rgb * _Flash * 0.6;
            o.Gloss = _Gloss;
            o.Specular = 0.5;
            o.Alpha = 1;
        }
        ENDCG
    }
}
