// Made with Amplify Shader Editor v1.9.9.1
// Available at the Unity Asset Store - http://u3d.as/y3X 
Shader "Atomic/UI_Button"
{
    Properties
    {
        _Size ("Logical size", Vector) = (128,128,0,0)
        _Radius ("Corner radius", Float) = 13
        _State ("Variant", Range(0,2)) = 0
        _Padding ("Effect padding", Float) = 0
        _Rarity ("Selection colour", Vector) = (1,.73,.18,1)
        _Hover ("Hover", Range(0,1)) = 0
        _Press ("Press", Range(0,1)) = 0
        
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
       LOD 0
        
        Pass
        {
            Name "Surface"
            Cull Off
            ZTest Always
            ZWrite Off
            CGPROGRAM
            #define ASE_VERSION 19901

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #define ATOMIC_BUTTON 1
            #include "Assets/Shaders/Atomic/AtomicSurface.cginc"
            
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                
            };
            
                        v2f vert(appdata v )
            {
                v2f o;
                
                float3 delta = float3(0,0,0);
                o.pos = UnityObjectToClipPos(v.vertex.xyz + delta);
                o.uv = v.uv;
                return o;
            }
            float4 frag(v2f IN ) : SV_Target
            {
                
                float lighting = 1.0;
                float relief = 1.0;
                float grain = 1.0;
                return atomicSurface(IN.uv,lighting,relief,grain);
            }
            ENDCG
        }
    }
	
	CustomEditor "AmplifyShaderEditor.MaterialInspector"
	Fallback Off
}

/*ASEBEGIN
Version=19901
Node;AmplifyShaderEditor.RangedFloatNode, AmplifyShaderEditor, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null;1;-380,-170;Inherit;False;Constant;_Float0;Float 0;0;0;Create;True;0;0;0;False;0;False;1;0;0;0;0;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode, AmplifyShaderEditor, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null;2;-380,0;Inherit;False;Constant;_Float1;Float 1;0;0;Create;True;0;0;0;False;0;False;1;0;0;0;0;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode, AmplifyShaderEditor, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null;3;-380,170;Inherit;False;Constant;_Float2;Float 2;0;0;Create;True;0;0;0;False;0;False;1;0;0;0;0;1;FLOAT;0
Node;AmplifyShaderEditor.TemplateMultiPassMasterNode, AmplifyShaderEditor, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null;0;0,0;Float;False;True;-1;3;AmplifyShaderEditor.MaterialInspector;0;1;Atomic/UI_Button;9092a99758d0a8c4a94ab0442c5635bd;True;Surface;0;0;Surface;4;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;True;1;RenderType=Opaque=RenderType;False;False;0;False;False;False;False;False;False;False;False;False;False;False;False;False;False;True;2;False;;False;False;False;False;False;False;False;False;False;False;False;True;2;False;;True;7;False;;False;False;True;3;False;0;;0;0;Standard;0;0;1;True;False;;False;0
WireConnection;0;0;1;0
WireConnection;0;1;2;0
WireConnection;0;2;3;0
ASEEND*/
//CHKSM=21622ADAD75C75FFA88730CC15051BA7BEF537EA