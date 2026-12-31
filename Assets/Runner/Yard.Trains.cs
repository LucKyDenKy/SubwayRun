using UnityEngine;
using static UnityEngine.Mathf;

internal sealed partial class Yard
{
    const int Alloy=0xc1c7cb, Sapphire=0x0071bf, Seal=0x111a23, Trim=0x757e86;
    const int Nose=19, Inox=20, Enamel=21, Window=22, Deck=23;
    readonly System.Collections.Generic.Dictionary<(float,bool),Mesh> metroMeshes=new();
    readonly System.Collections.Generic.Dictionary<(float,bool),Mesh> distantMeshes=new();
    readonly System.Collections.Generic.List<(Transform body,float length,bool express,MeshRenderer near,MeshRenderer far)> cars=new();
    internal int DistantCars {get;private set;}
    readonly Vector4[] footprints=new Vector4[4];
    static readonly int TrainBounds=Shader.PropertyToID("_TrainBounds");

    // Each of the two nearest 116 m sections contains at most two vehicles.
    // Read their actual transforms after Route.Place, even while paused or replaying.
    void UpdateTrainLight()
    {
        int count=0;
        DistantCars=0;
        foreach(var (body,length,express,near,far) in cars){
            if(!body.gameObject.activeInHierarchy)continue;
            Vector3 p=body.position;
            bool close=p.z<(Quality==2?98:Quality==1?73:52);
            if(near.enabled!=close){near.enabled=close;far.enabled=!close;}
            if(!close)DistantCars++;
            if(count==footprints.Length || p.z>95 || p.z+length< -6)continue;
            footprints[count++]=new Vector4(p.x,p.z,p.z+length,express?1:0);
            
        }
        while(count<footprints.Length)footprints[count++]=new Vector4(100,100,100,0);
        mat.SetVectorArray(TrainBounds,footprints);
    }

    public Transform Car(Transform root,float length,bool moving)
    {
        const string label="Metro";
        if(metroMeshes.TryGetValue((length,moving),out var mesh)){
            var copy=new GameObject(label);
            copy.transform.SetParent(root,false);
            copy.AddComponent<MeshFilter>().sharedMesh=mesh;
            copy.AddComponent<MeshRenderer>().sharedMaterial=mat;
            Register(copy.transform);
            return copy.transform;
        }

        bool rampEnd=length==24;
        float split=length>22?length*.51f:length;
        Shell(0,split,!rampEnd,moving);
        if(!rampEnd)Cab(moving);
        Equipment(0,split,!rampEnd);
        if(length>22){
            // Flexible gangway and steel tread plate maintain a continuous running surface.
            for(int i=0;i<9;i++)
                Box(0,1.86f,split+i*.052f,2.46f,2.39f,.052f,i%2==0?0x20242a:0x424448);
            Box(0,3.077f,split+.208f,2.04f,.106f,.46f,Trim,0,Deck);
            Shell(split+.41f,length,false);
            Equipment(split+.41f,length,false);
        }
        var car=Finish(label,root);
        metroMeshes.Add((length,moving),car.GetComponent<MeshFilter>().sharedMesh);
        // Keep the exact cab silhouette, front lamps and roof height at distance.
        // The distant body replaces the suspension, vents and seals.
        Shell(0,length,!rampEnd,moving);
        if(!rampEnd)Cab(moving);
        Box(0,.47f,length*.5f,2.12f,.38f,length-2,0x282d33);
        for(int side=-1;side<=1;side+=2){
            Box(side*.9f,3.16f,length*.5f,.35f,.15f,length-4,0x979da1,0,Deck);
            Box(side*1.322f,1.96f,length*.5f,.01f,1.08f,length-3,0x34434c,0,Window);
        }
        distantMeshes.Add((length,moving),Bake("Metro distant"));
        Register(car);
        return car;

        void Register(Transform t){
            var far=new GameObject("Metro distant");
            far.transform.SetParent(t,false);
            far.AddComponent<MeshFilter>().sharedMesh=distantMeshes[(length,moving)];
            var renderer=far.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.enabled=false;
            cars.Add((t,length,moving,t.GetComponent<MeshRenderer>(),renderer));
        }
    }

    // Quarter-ellipse at the roof shoulder. A raked superelliptic nose joins
    // the side tangentially. Use the same profile for fittings and wiper mounts.
    static float HalfShell(float y){
        float a=Clamp01((y-2.68f)/.45f);
        return 1.32f-.37f*(1-Sqrt(1-a*a))-.075f*Clamp01((.88f-y)/.37f);
    }
    static float Rake(float y)=>.025f+.127f*Pow(Max(0,y-1.04f),1.85f)+.28f*Max(0,.94f-y);
    static Vector3 OnCab(float x,float y,float lift=.006f){
        float t=Clamp01(Abs(x)/HalfShell(y));
        return new Vector3(x,y,Rake(y)+.91f*(1-Pow(1-Pow(t,2.55f),1/2.55f))-lift);
    }

    void Shell(float start,float end,bool cab,bool moving=false){
        int first=points.Count;
        const int steps=52,stride=steps+3;
        float[] levels={.51f,.59f,.72f,.84f,.93f,1.04f,1.16f,1.28f,1.4f,1.55f,1.7f,1.85f,
            2,2.15f,2.3f,2.45f,2.56f,2.68f,2.74f,2.81f,2.88f,2.94f,3,3.05f,3.085f,3.11f,3.125f,Route.Roof};
        for(int row=0;row<levels.Length;row++){
            float y=levels[row],w=HalfShell(y);
            for(int i=-1;i<=steps+1;i++){
                float x=w*Sin((Clamp(i,0,steps)/(float)steps-.5f)*PI);
                Vector3 p=i<0||i>steps?new Vector3(x,y,end):
                    cab?OnCab(x,y,0):new Vector3(x,y,start);
                int k=points.Count;
                points.Add(p);colors.Add(Tint(Alloy,cab?(moving?24:Nose):Inox));
                if(row==0||i==-1)continue;
                indices.Add(k-stride-1);indices.Add(k-1);indices.Add(k);
                indices.Add(k-stride-1);indices.Add(k);indices.Add(k-stride);
            }
        }
        // End plates must follow the entire grid so each curved row keeps a fixed stride.
        for(int row=1;row<levels.Length;row++){
            int right=first+row*stride,left=right-stride;
            Quad(points[left+stride-1],points[right+stride-1],points[right],points[left],Tint(Trim,Inox));
        }
        int top=first+(levels.Length-1)*stride;
        Vector3 mid=new(0,Route.Roof,(start+end)*.5f);
        for(int i=1;i<stride;i++)
            RoofTriangle(points[top+i],points[top+i-1]);
        RoofTriangle(points[top],points[top+stride-1]);
        void RoofTriangle(Vector3 a,Vector3 b){
            int k=points.Count;
            points.Add(mid);points.Add(a);points.Add(b);
            for(int j=0;j<3;j++){colors.Add(Tint(0xb5b7b6,Deck));indices.Add(k+j);}
        }
        float inset=cab?1.06f:0;
        Box(0,.566f,(start+end+inset)*.5f,2.49f,.13f,end-start-inset,0x313639);
    }

    void Cab(bool moving){
        // Amber pixel display behind the dark upper band.
        Box(0,2.657f,.287f,.712f,.155f,.058f,0x101921);
        string[] sign={"1111011100111","1000010100001","1111010100010","0001010100010","1111011100010"};
        for(int i=0;i<5;i++)
        for(int j=0;j<13;j++)if(sign[i][j]=='1')
            Box((j-6)*.025f,2.657f+(2-i)*.024f,.248f,.019f,.018f,.012f,moving?0xffbb50:0xb28353,0,7);
        for(int s=-1;s<=1;s+=2){
            Vector3 pivot=OnCab(.18f*s,1.38f,.037f);
            Tube(pivot,pivot+Vector3.back*.032f,.038f,.03f,Seal,12);
            Tube(pivot,OnCab(.596f*s,1.64f,.068f),.017f,.013f,Seal);
            Tube(OnCab(.497f*s,1.37f,.069f),OnCab(.741f*s,2.204f,.069f),.021f,.016f,Seal);
            // Wrap the lamp pods over the nose. The outermost lens doubles as a marker.
            for(int i=0;i<3;i++){
                float x=s*(.85f+.111f*i),y=1.13f+.04f*i+.044f*i*i;
                float r=i==0?.082f:i==1?.061f:.042f;
                Vector3 center=OnCab(x,y,.018f);
                Vector3 normal=(Vector3.back+Vector3.right*s*.63f).normalized;
                Tube(center-normal*.024f,center+normal*.025f,r*1.22f,r*1.15f,Trim,18,Inox);
                Tube(center+normal*.026f,center+normal*.036f,r,r*.91f,moving?0xffedbd:i==0?0xfa3833:0x581c1a,18,moving?26:i==0?7:0);
            }
            Box(s*.735f,.655f,.118f,.404f,.21f,.135f,Seal);
            Box(s*.735f,.655f,.044f,.277f,.139f,.028f,Trim,0,Inox);
            for(int i=0;i<4;i++)Box(s*.735f,.61f+i*.03f,.026f,.255f,.011f,.012f,0x2b3235);
            Tube(new Vector3(s*.79f,.48f,.51f),new Vector3(s*.35f,.48f,.013f),.069f,.054f,0x403e39);
        }
        Box(0,.453f,.508f,2.12f,.203f,.64f,0x222729);
        Box(0,.55f,.062f,.776f,.445f,.21f,Seal);
        Tube(new Vector3(0,.543f,.13f),new Vector3(0,.543f,-.193f),.191f,.122f,0x50473c,12);
        Box(0,.545f,-.225f,.372f,.263f,.16f,0x504b44);
        Box(0,.545f,-.305f,.321f,.204f,.019f,0x817865,0,Inox);
        for(int i=0;i<3;i++)Box(0,.641f+i*.024f,-.16f,.298f,.018f,.19f,0x363330);
        Box(0,.536f,-.322f,.173f,.143f,.027f,Seal);
        for(int s=-1;s<=1;s+=2)
            Tube(new Vector3(s*.13f,.585f,-.3f),new Vector3(s*.13f,.585f,-.341f),.032f,.029f,0x9e9787,6);
    }

    // Inset, round-cornered glazing and seals, viewed from either platform.
    void SidePanel(int side,float x,float y,float z,float width,float h,float r,int rgb,int kind){
        int center=points.Count;
        var color=Tint(rgb,kind);
        points.Add(new Vector3(side*x,y,z));colors.Add(color);
        for(int corner=0;corner<4;corner++){
            float a=corner==0||corner==3?1:-1,b=corner<2?1:-1;
            for(int j=0;j<=4;j++){
                float angle=PI*.5f*(corner+j*.25f);
                points.Add(new Vector3(side*x,y+(h*.5f-r)*a+r*Cos(angle),z+(width*.5f-r)*b+r*Sin(angle)));
                colors.Add(color);
            }
        }
        for(int i=0;i<20;i++){
            int k=center+1+i,l=center+1+(i+1)%20;
            indices.Add(center);indices.Add(side>0?k:l);indices.Add(side>0?l:k);
        }
    }

    void Pane(int s,float z,float w){
        SidePanel(s,1.343f,2.055f,z,w,1.116f,.129f,Seal,0);
        SidePanel(s,1.349f,2.056f,z,w-.077f,1.043f,.093f,0x324955,Window);
        Box(s*1.356f,1.514f,z,.016f,.022f,w-.17f,0x0b1319);
        Box(s*1.357f,2.551f,z,.012f,.012f,w-.19f,0x819297);
    }

    void Equipment(float start,float end,bool cab){
        float z0=start+(cab?2.22f:.22f),z1=end-.22f;
        float span=z1-z0,mid=(z1+z0)/2;
        int bays=RoundToInt(span/4.8f);
        float pitch=span/bays;
        for(int s=-1;s<=1;s+=2){
            Box(s*1.327f,1.407f,mid,.02f,.176f,span+.22f,Sapphire,0,Enamel);
            Box(s*1.328f,1.294f,mid,.02f,.021f,span+.22f,0x14477a);
            Box(s*1.316f,.871f,mid,.021f,.032f,span+.24f,0x4d5252);
            Box(s*1.294f,.731f,mid,.025f,.026f,span+.24f,0x585450);
            for(int i=0;i<bays*5;i++){
                float sideZ=z0+span*(i+.5f)/(bays*5);
                Box(s*1.319f,.844f,sideZ,.016f,.024f,.029f,0x3a3a39);
            }
            Box(s*1.323f,2.691f,mid,.021f,.061f,span+.24f,Trim,0,Inox);
            if(cab){
                Pane(s,1.709f,.801f);
                Box(s*1.328f,1.404f,1.69f,.02f,.175f,1.165f,Sapphire,0,Enamel);
                Box(s*1.327f,1.756f,2.156f,.02f,1.875f,.021f,Seal);
            }
            for(int j=0;j<bays;j++){
                float z=z0+pitch*(j+.5f);
                // Sliding door pair with recessed runners, rubber joint and step.
                SidePanel(s,1.339f,1.713f,z,1.626f,1.95f,.106f,Seal,0);
                SidePanel(s,1.341f,1.713f,z,1.559f,1.874f,.098f,Alloy,Inox);
                Box(s*1.352f,1.406f,z,.008f,.174f,1.56f,Sapphire,0,Enamel);
                Box(s*1.356f,1.713f,z,.012f,1.898f,.025f,Seal);
                Box(s*1.338f,.739f,z,.076f,.026f,1.67f,0x767367);
                Box(s*1.346f,2.724f,z,.032f,.041f,1.693f,0x444847);
                Box(s*1.33f,2.782f,z,.042f,.062f,.157f,Seal);
                Box(s*1.355f,2.782f,z,.012f,.035f,.095f,0xf7a94c);
                for(int q=-1;q<=1;q+=2){
                    Pane(s,z+q*.384f,.575f);
                    Box(s*1.353f,1.153f,z+q*.105f,.024f,.221f,.066f,0x272e2e);
                    Box(s*1.361f,1.163f,z+q*.104f,.026f,.132f,.022f,Trim);
                    float w=(pitch-1.91f)*.5f;
                    Pane(s,z+q*(pitch*.25f+.41f),w-.08f);
                }
                Box(s*1.328f,1.83f,z+pitch*.5f,.019f,1.72f,.01f,0x4e5455);
            }
        }
        for(int i=0;i<2;i++){
            float z=i==0?start+2.27f:end-1.91f;
            Box(0,.44f,z,1.964f,.28f,2.498f,0x212328);
            for(int s=-1;s<=1;s+=2){
                for(int q=-1;q<=1;q+=2){
                    float axle=z+q*.775f;
                    Vector3 P(float x)=>new(s*x,.481f,axle);
                    Tube(P(.662f),P(.843f),.308f,.308f,0x4b4741,20,Inox);
                    Tube(P(.848f),P(.873f),.262f,.26f,0x2d2b29,20);
                    Tube(P(.873f),P(1.078f),.096f,.073f,0x625646,12);
                    Box(s*1.023f,.49f,axle,.13f,.219f,.312f,0x433e36);
                }
                for(int k=0;k<5;k++)Box(s*1.058f,.351f+k*.045f,z,.22f,.031f,.27f,0x524f47);
            }
        }
        Box(0,.477f,mid,2.07f,.398f,span-5.2f,0x383839);
        RoofKit(start+(cab?1.53f:.04f),end);
    }

    void RoofKit(float start,float end){
        // Low-profile perimeter air handlers leave 1.36 m clear down the centre.
        float mid=(start+end)*.5f,span=end-start;
        int panels=CeilToInt(span/2.7f);
        for(int j=0;j<panels;j++){
            float z=start+(j+.5f)*span/panels;
            Box(0,3.135f,z,1.316f,.015f,span/panels-.038f,0xa7a9a6,0,Deck);
            for(int s=-1;s<=1;s+=2){
                Box(s*.62f,3.144f,z,.029f,.009f,span/panels-.082f,Trim);
                for(int q=-1;q<=1;q+=2)
                    Box(s*.596f,3.149f,z+q*(span/(2*panels)-.117f),.041f,.012f,.083f,0x605f59);
            }
        }
        for(int s=-1;s<=1;s+=2){
            Box(s*.99f,3.099f,mid,.155f,.069f,span,0x555d60);
            Box(s*1.044f,3.139f,mid,.052f,.016f,span,0xffc04a);
            for(int j=0;j<2;j++){
                float z=j==0?start+1.64f:end-1.64f;
                Box(s*.855f,3.18f,z,.365f,.117f,2.469f,0x565d61);
                Box(s*.855f,3.253f,z,.355f,.087f,2.344f,0xbec0bb,0,Deck);
                Box(s*.855f,3.298f,z,.25f,.012f,1.117f,0x283034);
                for(int i=-8;i<=8;i++)
                    Box(s*.855f,3.31f,z+i*.063f,.27f,.02f,.029f,Trim,0,Inox);
                for(int q=-1;q<=1;q+=2){
                    Vector3 p=new(s*.855f,3.299f,z+q*.85f);
                    Tube(p,p+Vector3.up*.01f,.135f,.135f,0x232830,18);
                    for(int k=-3;k<=3;k++)
                        Box(p.x+k*.032f,3.315f,p.z,.012f,.012f,.245f-.011f*k*k,Trim);
                }
            }
            for(int k=0;k<3;k++){
                float x=s*(.734f+k*.061f);
                Tube(new Vector3(x,3.162f,start+2.81f),new Vector3(x,3.162f,end-2.81f),.019f,.019f,0x646865,6);
            }
        }
    }

    public Transform Ramp(Transform root)
    {
        var a=new Vector3(-1.31f,.025f,0);
        var b=new Vector3(1.31f,.025f,0);
        var rise=new Vector3(0,3.105f,16);
        Quad(a,a+rise,b+rise,b,Tint(0x666763,25));
        for(int s=-1;s<=1;s+=2){
            var p=s<0?a:b;
            var end=p+Vector3.forward*16;
            Quad(p,p+rise,end,p,Tint(0x323738));
            Quad(p,end,p+rise,p,Tint(0x323738));
            Tube(p,p+rise,.054f,.054f,0xffab24);
            for(int j=1;j<16;j++){
                var mid=new Vector3(0,.05f+3.105f*j/16,j);
                Tube(mid+new Vector3(s*.68f,-.067f,-.34f),mid,.046f,.046f,0xffbd32);
            }
        }
        return Finish("Roof access",root);
    }

    // Tall maintenance closure. Red illuminated cross means change lane.
    public Mesh Barricade()
    {
        Box(0,1.38f,0,2.58f,2.72f,.21f,0x283542);
        for(int j=0;j<11;j++)
            Box(0,.27f+j*.204f,-.123f,2.43f,.036f,.043f,0x455361);
        for(int s=-1;s<=1;s+=2){
            Box(1.22f*s,1.4f,-.148f,.13f,2.8f,.125f,0x9e9c95);
            Box(0,1.42f+s*1.14f,-.157f,2.65f,.234f,.091f,0xff9a32,0,12);
            Box(0,1.47f,-.209f,1.88f,.184f,.073f,0x561817,s*45);
            Box(0,1.47f,-.254f,1.75f,.116f,.022f,0xff3324,s*45,7);
            Box(1.16f*s,2.84f,0,.179f,.133f,.18f,0xff4825,0,7);
        }
        return Bake("Track closure");
    }

    public MeshFilter CreateGateSlot(Transform parent){
        var slot=new GameObject("Gate");
        slot.transform.SetParent(parent,false);
        slot.SetActive(false);
        var filter=slot.AddComponent<MeshFilter>();
        slot.AddComponent<MeshRenderer>().sharedMaterial=mat;
        return filter;
    }
    public Mesh Gate(bool high)
    {
        float y=high?1.38f:.67f;
        for(int s=-1;s<=1;s+=2){
            Box(s*1.12f,y/2,0,.09f,y,.12f,0x4c5256);
            Box(s*1.12f,.085f,0,.34f,.17f,.52f,Dark);
        }
        Box(0,y,0,2.57f,.31f,.13f,high?0xffc130:0xf7681c,0,12);
        if(high)Box(0,2.06f,0,2.54f,1.05f,.12f,0x414d52);
        for(int s=-1;s<=1;s+=2)
            Box(s*.26f,y+.51f,-.1f,.72f,.103f,.06f,White,high?s*34:-s*34,7);
        return Bake(high?"Slide":"Jump");
    }
}
