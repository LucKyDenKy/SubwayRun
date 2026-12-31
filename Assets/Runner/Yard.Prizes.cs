using UnityEngine;
using static UnityEngine.Mathf;

internal sealed partial class Yard
{
    public Transform Medal(Prize type,Transform parent)
    {
        bool coin=type==Prize.Coin;
        int trim=type switch { Prize.Magnet=>0xff4864,Prize.Double=>0x55fbc2,Prize.Shield=>0x52bcff,_=>0xffc127 };
        float radius=coin?.202f:.348f;
        void Disc(float r,float depth,int color,int kind){
            Tube(Vector3.back*depth,Vector3.forward*depth,r,r,color,36,kind);
        }
        Disc(radius,.035f,trim,14);
        Disc(radius*.91f,.039f,coin?0x994200:0x0b2432,14);
        Disc(radius*.80f,.041f,coin?0xf29112:0x103748,14);

        for(int s=-1;s<=1;s+=2){
            float z=s*.047f;
            void Mark(float x,float y,float w,float h,float angle=0,int rgb=0xfff2bd){
                Box(x,y,z,w,h,.01f,rgb,angle,7);
            }
            if(coin){
                // Raised four-point compass stamp on both faces.
                for(int j=0;j<4;j++){
                    var rot=Quaternion.Euler(0,0,90*j);
                    var a=new Vector3(0,0,z);
                    var b=a+rot*new Vector3(.04f,.04f);
                    var c=a+rot*new Vector3(0,.126f);
                    var d=a+rot*new Vector3(-.04f,.04f);
                    if(s>0)Quad(a,b,c,d,Tint(0xffdc72,7));
                    else Quad(a,d,c,b,Tint(0xffdc72,7));
                }
            }
            if(type==Prize.Magnet){
                for(int i=-1;i<=1;i+=2){
                    Mark(i*.116f,.018f,.075f,.185f,0,trim);
                    Mark(i*.116f,.158f,.075f,.067f);
                    Mark(i*.085f,-.105f,.076f,.133f,45*i,trim);
                }
                Mark(0,-.149f,.126f,.072f,0,trim);
            }
            if(type==Prize.Double){
                Mark(-.085f,.142f,.145f,.045f);
                Mark(-.085f,0,.145f,.045f);
                Mark(-.085f,-.142f,.145f,.045f);
                Mark(-.028f,.074f,.042f,.144f);
                Mark(-.144f,-.074f,.042f,.144f);
                Mark(.111f,0,.042f,.21f,37,trim);
                Mark(.111f,0,.042f,.21f,-37,trim);
            }
            if(type==Prize.Shield){
                for(int i=-1;i<=1;i+=2){
                    Mark(i*.076f,.145f,.17f,.04f,-17*i,trim);
                    Mark(i*.147f,.028f,.04f,.19f,0,trim);
                    Mark(i*.077f,-.13f,.04f,.206f,-48*i,trim);
                }
                Mark(-.045f,-.025f,.04f,.079f,46);
                Mark(.033f,.011f,.04f,.153f,-37);
            }
        }
        var result=Finish(type.ToString(),parent);
        result.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return result;
    }
}
