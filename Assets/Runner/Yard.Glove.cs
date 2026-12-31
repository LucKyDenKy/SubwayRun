using UnityEngine;
using static UnityEngine.Mathf;

internal sealed partial class Yard
{
    // Sweep elliptical cross sections from forearm to knuckles, in hand space.
    void Sleeve(int side,int fabric,params (float z,float x,float y,float w,float h)[] rings)
    {
        const int count=32;
        int start=points.Count;
        for(int j=0;j<rings.Length;j++){
            var r=rings[j];
            for(int k=0;k<count;k++){
                float a=k*PI*2/count;
                float crease=r.z<-.10f?1+.036f*Sin(a*6+j*.64f):1;
                points.Add(new Vector3(side*r.x+r.w*Cos(a)*crease,r.y+r.h*Sin(a)*crease,r.z));
                colors.Add(Tint(fabric,6,.84f+.16f*Sin(a)));
                if(j==0)continue;
                int i=start+(j-1)*count+k,n=start+(j-1)*count+(k+1)%count;
                indices.Add(i);indices.Add(n);indices.Add(n+count);
                indices.Add(i);indices.Add(n+count);indices.Add(i+count);
            }
        }
    }

    readonly int[] worn={0,4,8,12};
    internal void Dress(int[] items){
        if(items[0]==worn[0] && items[1]==worn[1] && items[2]==worn[2] && items[3]==worn[3])return;
        items.CopyTo(worn,0);
        for(int i=0;i<2;i++){
            var filter=hands[i].GetComponent<MeshFilter>();
            var old=filter.sharedMesh;
            Glove(i*2-1,items);
            filter.sharedMesh=Bake("Glove "+i);
            Object.Destroy(old);
        }
    }
    internal void ShowHands(bool show){
        foreach(var hand in hands)hand.gameObject.SetActive(show);
    }
    internal void InspectHand(bool right,float angle){
        for(int i=0;i<2;i++){
            int s=i*2-1;
            hands[i].gameObject.SetActive((s==1)==right);
            // Frame the accessory around the wrist rather than the fist.
            var rotation=Quaternion.LookRotation(new Vector3(-s*.83f,.56f,.18f),
                new Vector3(-.3f,.16f,-1))*Quaternion.Euler(0,0,angle);
            Vector3 pivot=new Vector3(s*.023f,.04f,-.148f);
            hands[i].SetLocalPositionAndRotation(new Vector3(.214f,.013f,.57f)-rotation*pivot,rotation);
        }
    }
    void Glove(int s,int[] items=null)
    {
        int Nylon=items==null?0x354044:Gear.Tint[items[1]];
        int Leather=items==null?0x282829:Gear.Tint[items[0]];
        const int Trim=0x14181a, Piping=0x9c855f;
        Sleeve(s,Nylon,(-.38f,.15f,-.31f,.09f,.11f),(-.26f,.091f,-.18f,.076f,.093f),
            (-.215f,.068f,-.115f,.072f,.078f),(-.192f,.054f,-.096f,.077f,.075f),
            (-.187f,.048f,-.09f,.063f,.064f),(-.162f,.034f,-.073f,.073f,.072f),
            (-.145f,.026f,-.057f,.066f,.061f),(-.134f,.020f,-.046f,.072f,.067f),
            (-.123f,.016f,-.04f,.061f,.058f),(-.115f,.014f,-.035f,.061f,.061f),
            (-.106f,.012f,-.033f,.051f,.05f),(-.094f,.01f,-.025f,.044f,.044f));
        Sleeve(s,Trim,(-.122f,.017f,-.039f,.058f,.053f),(-.113f,.014f,-.034f,.059f,.057f),
            (-.09f,.008f,-.021f,.051f,.050f),(-.082f,.006f,-.018f,.048f,.048f));
        Sleeve(s,Piping,(-.102f,.011f,-.027f,.056f,.054f),(-.099f,.01f,-.026f,.056f,.054f));
        Sleeve(s,Leather,(-.107f,.012f,-.029f,.046f,.046f),(-.082f,.006f,-.018f,.046f,.046f),
            (-.070f,.004f,-.01f,.044f,.043f),(-.045f,.002f,.002f,.041f,.043f),
            (-.019f,.002f,.014f,.039f,.049f),(.009f,.004f,.023f,.036f,.053f),
            (.021f,.003f,.026f,.041f,.055f),(.037f,.004f,.028f,.038f,.051f),
            (.047f,.006f,.03f,.029f,.043f),(.055f,.006f,.03f,.017f,.028f),(.058f,.006f,.03f,0,0));
        // Four fingers curl inwards. Each digit has its own flexion angle and pad.
        for(int j=0;j<4;j++){
            float y=.064f-.023f*j,z=.046f+.004f*Sin(j*PI/2)-.005f*j;
            float r=j==3?.0128f:.0141f;
            Vector3 a=new(.016f*s,y,z-.022f),b=new(.020f*s,y,z),
                c=new(-.008f*s,y-.002f,z+.017f),d=new(-.029f*s,y-.004f,z+.003f),
                e=new(-.031f*s,y-.006f,z-.023f);
            Tube(a,b,r,r,0x343539,14,6);
            Tube(b,c,r*1.05f,r,Leather,14,6);
            Tube(c,d,r,r*.95f,Trim,14,6);
            Tube(d,e,r,r*.92f,Leather,14,6);
            Tube(e,e+new Vector3(s*.003f,0,-.009f),r*.92f,r*.45f,Leather,14,6);
            Tube(Vector3.Lerp(b,c,.17f),Vector3.Lerp(b,c,.5f),r*1.1f,r*1.08f,0x464647,16,6);
            Tube(Vector3.Lerp(c,d,.24f),Vector3.Lerp(c,d,.32f),r*1.045f,r*1.04f,0x595753,14,6);
        }
        Sleeve(s,0x383638,(-.057f,-.012f,.017f,.009f,.009f),(-.032f,-.024f,.032f,.019f,.023f),
            (-.006f,-.033f,.05f,.020f,.023f),(.011f,-.038f,.059f,.019f,.019f),
            (.028f,-.041f,.06f,.017f,.017f),(.044f,-.04f,.051f,.015f,.016f),
            (.052f,-.037f,.045f,.012f,.012f),(.057f,-.032f,.042f,0,0));
        // A reinforced wrist tab and two rows of stitching on the cuff.
        Sleeve(s,0x4c5051,(-.086f,.007f,-.019f,.051f,.049f),(-.081f,.006f,-.017f,.051f,.049f),
            (-.073f,.005f,-.013f,.048f,.047f),(-.071f,.004f,-.011f,.046f,.044f));
        for(int j=0;j<42;j++){
            float t=2*PI*j/42f;
            Vector3 Rim(float a)=>new(s*.006f+.051f*Cos(a),-.017f+.049f*Sin(a),-.080f);
            Tube(Rim(t),Rim(t+.09f),.00069f,.00069f,0xab9a83,5,6);
        }
        // The watch is on the left wrist, the woven band on the right.
        int accessory=items==null?0:Gear.Tint[items[s<0?2:3]];
        if(accessory!=0){
            Sleeve(s,accessory,(-.169f,.038f,-.078f,.08f,.08f),(-.16f,.034f,-.072f,.081f,.079f),
                (-.139f,.024f,-.052f,.08f,.077f),(-.129f,.019f,-.043f,.077f,.074f));
            if(s<0){
                Box(-.023f,.022f,-.148f,.079f,.036f,.069f,0x18252c,0,20);
                Box(-.023f,.042f,-.148f,.079f,.013f,.073f,accessory,0,20);
                Box(-.023f,.05f,-.148f,.068f,.006f,.06f,0x081321);
                for(int j=0;j<7;j++){
                    float len=.008f+.016f*(1+Sin(j*2.1f))*.5f;
                    Box(-.047f+j*.008f,.054f,-.158f+len/2,.005f,.002f,len,0x66ffbf,0,7);
                }
                Box(-.023f,.054f,-.168f,.05f,.002f,.003f,0xffffff,0,7);
                for(int j=0;j<4;j++){
                    float px=-.057f+(j%2)*.068f,pz=-.176f+j/2*.056f;
                    Tube(new Vector3(px,.05f,pz),new Vector3(px,.053f,pz),.002f,.002f,0x506070,10);
                }
                Box(.019f,.027f,-.143f,.009f,.015f,.02f,0xa5acb3,0,20);
                Box(-.038f,.054f,-.127f,.024f,.002f,.003f,accessory,0,7);
            }else{
                Sleeve(s,Trim,(-.153f,.03f,-.065f,.082f,.08f),(-.148f,.028f,-.06f,.082f,.08f));
            }
        }
        // Reinforcement seam along the thumb.
        for(int k=0;k<15;k++){
            float t=k/15f;
            Vector3 p=new(s*(-.039f-.009f*Sin(PI*t)),.047f+.028f*Sin(t*2.35f),-.026f+.067f*t);
            Tube(p,p+new Vector3(0,.0026f*Cos(2.35f*t),.0027f),.00055f,.00055f,0x998b76,5,6);
        }
    }
}
