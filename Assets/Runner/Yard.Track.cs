using UnityEngine;
using static UnityEngine.Mathf;

internal sealed partial class Yard
{
    const float Pitch=.6f, Rail=.7525f, Tile=8*Pitch;
    readonly Transform[,] detail=new Transform[3,5];
    readonly System.Random random=new(3812);
    float R(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());

    Color Tint(int rgb,int kind=0,float value=1)
    {
        if(!palette.TryGetValue(rgb,out var c))
            palette[rgb]=c=new Color((rgb>>16)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f).linear;
        c*=value;
        c.a=kind*.1f;
        return c;
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
    {
        int k=points.Count;
        points.Add(a);points.Add(b);points.Add(c);points.Add(d);
        for(int i=0;i<4;i++) colors.Add(tint);
        indices.Add(k);indices.Add(k+1);indices.Add(k+2);
        indices.Add(k);indices.Add(k+2);indices.Add(k+3);
    }

    // Ring order follows the axis of the tube. The two ends can have different radii.
    void Tube(Vector3 a,Vector3 b,float r,float end,int rgb,int sides=8,int kind=0)
    {
        Vector3 axis=(b-a).normalized;
        Vector3 u=Vector3.Cross(axis,Abs(axis.y)>.96f?Vector3.right:Vector3.up).normalized;
        Vector3 v=Vector3.Cross(axis,u);
        Color tint=Tint(rgb,kind);
        int k=points.Count;
        for(int j=0;j<sides;j++){
            float t=j*2*PI/sides;
            var n=u*Cos(t)+v*Sin(t);
            points.Add(a+r*n);points.Add(b+end*n);
            colors.Add(tint);colors.Add(tint);
            int i=k+2*j,f=k+2*((j+1)%sides);
            indices.Add(i);indices.Add(f);indices.Add(i+1);
            indices.Add(f);indices.Add(f+1);indices.Add(i+1);
            if(j>0 && j<sides-1){
                indices.Add(k);indices.Add(f);indices.Add(i);
                indices.Add(k+1);indices.Add(i+1);indices.Add(f+1);
            }
        }
    }

    // Dimensions in metres. Extrude the rail foot, rolled web, rounded head and wear strip.
    void Rails(float center)
    {
        float[] profileX={.075f,.075f,.056f,.019f,.009f,.008f,.013f,.031f,.035f,.035f,.032f,.024f,0};
        float[] profileY={.008f,.019f,.025f,.032f,.043f,.118f,.129f,.135f,.142f,.163f,.172f,.177f,.178f};
        for(int sign=-1;sign<=1;sign+=2){
            float x=center+sign*Rail;
            for(int s=-1;s<=1;s+=2){
                for(int j=1;j<profileX.Length;j++){
                    var a=new Vector3(x+s*profileX[j-1],profileY[j-1],0);
                    var b=new Vector3(x+s*profileX[j],profileY[j],0);
                    if(s<0) (a,b)=(b,a);
                    Vector3 span=Vector3.forward*Length;
                    Quad(a,b,b+span,a+span,j>=11?Tint(0xa8a5a1,3):Tint(0x734834,10,j<6?.77f:1));
                }
            }
        }
    }

    void Track(int id)
    {
        Box(0,-.166f,12,13,.24f,24,0x716b64,0,1);
        for(int lane=-1;lane<=1;lane++){
            float x=lane*3.2f;
            Rails(x);
            for(int j=0;j<40;j++){
                float z=(j+.5f)*Pitch;
                var color=Tint(0x998f7e,2,R(.67f,1.08f));
                // Cast concrete sleepers with a shallow waist and chamfered upper edges.
                float[] xs={-1.27f,-1.235f,-.56f,-.32f,.32f,.56f,1.235f,1.27f};
                float[] ys={-.03f,-.005f,-.005f,-.028f,-.028f,-.005f,-.005f,-.03f};
                for(int m=1;m<xs.Length;m++){
                    var a=new Vector3(x+xs[m-1],ys[m-1],z-.108f);
                    var b=new Vector3(x+xs[m],ys[m],z-.108f);
                    var span=Vector3.forward*.216f;
                    Quad(a,a+span,b+span,b,color);
                    var c=new Vector3(a.x,-.074f,z-.137f);
                    var d=new Vector3(b.x,-.074f,z-.137f);
                    Quad(a,b,d,c,color);
                    span.z=.274f;
                    Quad(c+span,d+span,b+Vector3.forward*.216f,a+Vector3.forward*.216f,color);
                }
                for(int s=-1;s<=1;s+=2)
                    Box(x+s*Rail,0,z,.313f,.017f,.194f,0x352b25);
            }
        }
    }

    void Fasteners(float z)
    {
        for(int s=-1;s<=1;s+=2)
        for(int q=-1;q<=1;q+=2){
            float x=s*Rail;
            Vector3 bolt=new(x+.119f*q,.01f,z);
            Tube(bolt,bolt+Vector3.up*.038f,.026f,.026f,0x48342a,6);
            Tube(bolt+Vector3.up*.037f,bolt+Vector3.up*.055f,.017f,.017f,0x73665b,6);
            for(int t=-1;t<=1;t+=2){
                Vector3 a=new(x+.057f*q,.033f,z+t*.05f);
                Vector3 b=new(x+.089f*q,.058f,z+t*.06f);
                Vector3 c=new(x+.132f*q,.032f,z+t*.014f);
                Tube(a,b,.009f,.01f,0x684634,5);
                Tube(b,c,.01f,.009f,0x86533c,5);
            }
        }
    }

    // Irregular fractured stones share a mesh for each short stretch of track.
    void Stones()
    {
        int[] rock={0x77716b,0x77736d,0x646263,0x968c7f,0x857767,0x514b48,0x756e6a};
        for(int ix=0;ix<52;ix++)
        for(int iz=0;iz<80;iz++){
            float x=(ix+R(.1f,.9f))*3.2f/52-1.6f,z=(iz+R(.1f,.9f))*Tile/80;
            float gap=Abs(z%Pitch-.3f);
            if(Abs(x)<1.27f && gap<.135f) continue;
            float h=R(.018f,.052f);
            var c=Tint(rock[random.Next(rock.Length)],11,R(.65f,1.15f));
            var tip=new Vector3(x+R(-.022f,.022f),-.052f+h,z+R(-.018f,.018f));
            float angle=R(0,6.28f);
            Vector3 first=default,last=default;
            for(int j=0;j<=5;j++){
                float t=angle+1.256637f*j;
                Vector3 p=j==5 ? first : new Vector3(x+Cos(t)*R(.03f,.057f),R(-.059f,-.038f),z+Sin(t)*R(.028f,.051f));
                if(j==0) first=p;
                else{
                    int k=points.Count;
                    points.Add(tip);points.Add(p);points.Add(last);
                    colors.Add(c);var baseColor=c*.51f;baseColor.a=c.a;
                    colors.Add(baseColor);colors.Add(baseColor);
                    indices.Add(k);indices.Add(k+1);indices.Add(k+2);
                }
                last=p;
            }
        }
    }

    void MakeDetail(Transform root)
    {
        for(int i=0;i<3;i++){
            Stones();
            for(int j=0;j<8;j++)Fasteners((j+.5f)*Pitch);
            var t=Finish("Ballast & spring clips",root);
            // Reuse meshes. Do not rasterize several hundred thousand small faces into the shadow map.
            t.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            for(int j=0;j<5;j++)detail[i,j]=j==0?t:Object.Instantiate(t,root);
        }
    }

    internal int DetailRows=>3+Quality;

    void MoveDetail(float z)
    {
        int offset=FloorToInt(z/Tile);
        for(int j=0;j<5;j++){
            int n=offset+j;
            for(int i=0;i<3;i++)
                {
                var tile=detail[i,(n+i)%5];
                bool visible=j<DetailRows;
                if(tile.gameObject.activeSelf!=visible)tile.gameObject.SetActive(visible);
                if(visible)tile.localPosition=new Vector3((i-1)*3.2f,0,n*Tile-z);
            }
        }
    }
}
