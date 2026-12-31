using UnityEngine;
using static UnityEngine.Mathf;

internal sealed partial class Yard
{
    const int District=72;
    public const int CityLoop=12*District;
    readonly Transform[] city=new Transform[CityLoop/District];
    readonly int[] stucco={0xeee1c9,0xd5c9b9,0xeeeae1,0xd6d4ce,0xccb49b,0xe1d8ce};
    readonly int[] mirror={0x72adcf,0x779cb5,0x97bed1,0x82b8d0,0xa3bcca};

    readonly System.Collections.Generic.List<(Vector3 center,Vector3 u,Vector3 v,Color color)> sprigs=new();
    // Generate a cluster of tapered leaves once, with mipmaps for distant trees.
    Material LeafMaterial()
    {
        const int n=192;
        var pixels=new Color32[n*n];
        var seed=new System.Random(414);
        for(int j=0;j<175;j++){
            float angle=j*2.4f,dist=72*Sqrt((float)seed.NextDouble());
            float x=96+Cos(angle)*dist,y=96+Sin(angle)*dist;
            float tilt=angle+(float)seed.NextDouble()*3-1.5f;
            float dx=Cos(tilt),dy=Sin(tilt);
            float size=seed.Next(9,20),luma=seed.Next(58,212);
            for(int a=(int)x-19;a<=x+19;a++)
            for(int b=(int)y-19;b<=y+19;b++){
                float ax=(a-x)*dx+(b-y)*dy,ay=(a-x)*dy-(b-y)*dx;
                float weight=1-ax*ax/(size*size)-Abs(ay)/(size*.49f);
                if(weight<0)continue;
                byte value=(byte)Min(255,luma*(ay>0?1:.68f)+weight*43);
                pixels[b*n+a]=new Color32(value,value,value,255);
            }
        }
        var texture=new Texture2D(n,n,TextureFormat.RGBA32,true,true){filterMode=FilterMode.Trilinear};
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        var material=new Material(Resources.Load<Shader>("Canopy"));
        material.SetTexture("_Leaves",texture);
        return material;
    }

    // Broadleaf clusters. Darken inner leaves, keep the sunlit fringe irregular.
    void Tree(float x,float z,float y,float radius)
    {
        Vector3 basePoint=new(x,-13,z),top=new(x,y,z);
        Tube(basePoint,top,.39f,.13f,0x57432f);
        for(int i=0;i<10;i++){
            float a=i*2.4f;
            var tuft=top+new Vector3(Cos(a),R(-.75f,.82f),Sin(a))*radius*R(.24f,.89f);
            Tube(Vector3.Lerp(basePoint,top,.66f),tuft,.115f,.042f,0x624c38,5);
            for(int b=0;b<92;b++){
                var leaf=new Vector3(R(-1,1),R(-.92f,.93f),R(-1,1));
                Vector3 center=tuft+leaf*radius*.425f;
                float size=radius*R(.072f,.159f);
                var u=new Vector3(size,R(-size,size),R(-size,size));
                var v=new Vector3(R(-size,size),size,R(-size,size));
                float light=Clamp(.63f+.4f*leaf.y-.24f*leaf.x+(center.y-y)/radius*.31f,.21f,1.43f);
                var c=Tint(b%4==0?0x9ba93e:0x527121,8,light*R(.48f,1.21f));
                sprigs.Add((center,u,v,c));
            }
        }
    }

    void Apartment(float x,float z,int floors,float width,int key,bool near)
    {
        float height=floors*3,roof=height-13,mid=height*.5f-13;
        int wall=stucco[key%stucco.Length],side=x>0?1:-1;
        Box(x,mid,z,width,height,15,wall,0,16);
        Box(x,roof,z,width+.64f,.46f,15.62f,0xaca399);
        Box(x,roof+1.38f,z,width*.49f,2.76f,9,wall,0,16);
        Box(x,roof+2.87f,z,width*.52f,.21f,9.42f,0xb6ada2);
        if(!near){
            for(int i=-1;i<=1;i+=2){
                Box(x+i*(width*.5f-1.3f),mid,z-7.8f,1.27f,height,.79f,wall);
                Box(x-side*(width*.5f+.23f),mid,z+i*5.4f,.74f,height,1.17f,wall);
            }
            return;
        }
        for(int j=-1;j<=1;j+=2){
            float edge=x+j*(width*.5f-.75f);
            Box(edge,mid,z-7.74f,1.49f,height,.84f,wall,0,5);
            Box(x-side*(width*.5f+.25f),mid,z+5.2f*j,.92f,height,1.24f,wall,0,5);
        }
        Box(x,mid+1.35f,z-8.16f,3.9f,height+2.7f,2.5f,wall,0,16);
        Box(x,roof+2.74f,z-8.16f,4.46f,.33f,2.93f,wall);
        for(int f=1;f<=floors;f++){
            float y=f*3-13;
            Box(x-side*(width*.5f+.54f),y,z,1.75f,.26f,9.45f,wall);
            Box(x-side*(width*.5f+1.35f),y+.55f,z,.1f,.86f,9.42f,0x849396,0,4);
            if(f%5==0)Box(x,y,z-7.5f,width+.4f,.33f,.93f,wall);
            Box(x+side*2.6f,y-.85f,z-7.86f,.9f,.62f,.83f,0x999894);
        }
        if(key%3==0){
            Box(x,roof+5,z,5,5,5,wall,0,16);
            Box(x,roof+7.56f,z,6.92f,.32f,6.91f,wall);
            Tube(new Vector3(x,roof+7,z),new Vector3(x,roof+15,z),.11f,.049f,Steel);
        }
    }

    void Office(float x,float z,float h,float w,int key,bool detail)
    {
        int tint=mirror[key%mirror.Length];
        float cap=h-13;
        // Bevel all four corners, preserving the curtain wall around the perimeter.
        float r=w*.5f,k=r*(key%3==0?.59f:.87f);
        Vector2[] outline={new(-k,-r),new(k,-r),new(r,-k),new(r,k),new(k,r),new(-k,r),new(-r,k),new(-r,-k)};
        for(int j=0;j<8;j++){
            Vector2 a=outline[j],b=outline[(j+1)%8];
            Vector3 p=new(x+a.x,-13,z+a.y),q=new(x+b.x,-13,z+b.y);
            var up=Vector3.up*h;
            Quad(p,p+up,q+up,q,Tint(tint,15));
            if(!detail)continue;
            Tube(p,p+up,.136f,.136f,0xb5b8b9,5);
            if(j%2==0 && key%3!=0)for(int i=1;i<=4;i++){
                Vector3 rib=Vector3.Lerp(p,q,i/5f);
                Tube(rib,rib+up,.119f,.119f,0x929c9e,5);
            }
            for(float y=cap;y>0;y-=18)
                Tube(new Vector3(p.x,y,p.z),new Vector3(q.x,y,q.z),.21f,.21f,0x7f8c90,6);
        }
        Box(x,cap+1,z,w*.67f,3.35f,w*.69f,0x798891,0,15);
        if(detail){
            for(int i=-3;i<=3;i++)
                Box(x+w*i/10,cap+3,z,.5f,1.14f,w*.58f,0xa7a4a0);
            if(key%2==0){
                Box(x,cap+4,z,5,4,6,0x8098ae,0,15);
                Tube(new Vector3(x,cap+6,z),new Vector3(x,cap+16,z),.12f,.046f,Steel);
            }
        }
    }

    void Boulevard(int id)
    {
        Box(0,-13.26f,36,390,.46f,72,0x687040);
        for(int s=-1;s<=1;s+=2){
            Box(s*16,-13,36,18,.15f,72,0x515458);
            for(int m=0;m<4;m++){
                for(int j=0;j<9;j++)Box(s*(9+4*m),-12.92f,4+8*j,.14f,.022f,3.36f,0xe2dcc8);
            }
            for(int j=0;j<4;j++){
                float z=10+18*j;
                int key=(id*11+j*5+s+3)%13;
                Tree(s*R(11,14),z,R(-5,key%4==0?2:-2),R(3.1f,4.81f));
                if(key%3==1)Tree(s*R(25,29),z+6,R(-3,1),5.3f);
                Box(s*26,-8,z,.18f,10,.18f,Steel);
                Box(s*24.5f,-3,z,3.18f,.16f,.27f,0x7c8183);
                Box(s*22.89f,-3,z,1.26f,.19f,.44f,0x32363b);
                if(key%3==0)Apartment(s*37,z,4+key%4,14,key,false);
            }
            int n=2*id+(s+1)/2;
            if(n%5==1||n%5==3)Apartment(s*R(51,65),22,random.Next(12,21),18,n,true);
            if(n%4==2||n%4==3)Office(s*R(64,75),52,R(64,91),25,n,true);
            else if(n%4==0)Apartment(s*54,54,random.Next(7,14),21,n,true);
            for(int j=0;j<3;j++){
                float x=s*R(102,122),z=12+j*24;
                if((j+n)%4==2)Office(x,z,R(68,121),23,n+j,true);
                else Apartment(x,z,random.Next(10,24),20,n+j,false);
                Apartment(s*R(151,179),z,random.Next(9,29),22,3*n+j,false);
            }
        }
    }

    void Hills(int layer)
    {
        // Continuous terrain ridges behind the distant city.
        const int steps=440,depth=38;
        Vector3[] row=new Vector3[steps+1];
        for(int k=0;k<=depth;k++){
            Vector3 prev=default,diag=default;
            for(int i=0;i<=steps;i++){
                float x=3.1f*(i-steps/2),z=390+layer*168+5*k;
                float n=0,amp=1;
                for(float f=.006f;f<.25f;f*=2.07f){
                    n+=amp*(PerlinNoise(301+x*f,18+z*f)-.5f);
                    amp*=.5f;
                }
                float ridge=89+layer*30+27*Sin(.019f*x-1.28f+3*layer)+n*66;
                Vector3 v=new(x,-15+Sin(k*PI/depth)*ridge,z);
                if(i>0 && k>0)
                    Quad(diag,prev,v,row[i],Tint(layer==0?0x4e672f:0x586f5e,17,.77f+.56f*n));
                diag=row[i];row[i]=v;prev=v;
            }
        }
    }

    // Keep compact leaf clusters for each district. Four recyclable GPU meshes
    // cover the previous, current and next two districts, even at the loop seam.
    readonly (Vector3 center,Vector3 u,Vector3 v,Color color)[][] clusters=
        new (Vector3,Vector3,Vector3,Color)[CityLoop/District][];
    readonly MeshFilter[] crowns=new MeshFilter[CityLoop/District];
    readonly Mesh[] silhouettes=new Mesh[CityLoop/District];
    readonly Mesh[] full=new Mesh[4];
    readonly int[] residents={-1,-1,-1,-1};
    internal int Uploads {get;private set;}
    internal int DenseDistricts {get;private set;}
    internal int LeafTriangles {get;private set;}
    internal int FullLeafTriangles {get;private set;}

    void Leaves(int district,Mesh mesh,int stride,float scale){
        var source=clusters[district];
        for(int i=0;i<source.Length;i+=stride){
            var (p,u,v,c)=source[i];
            u*=scale;v*=scale;
            Quad(p-u-v,p+u-v,p+u+v,p-u+v,c);
        }
        // The canopy shader derives UVs from the vertex ID and needs no normals.
        mesh.Clear();
        mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
        points.Clear();colors.Clear();indices.Clear();
    }

    // Verification checks the actual bound mesh, including warm-cache hits.
    internal bool CheckDistricts(float z,out int district){
        district=FloorToInt(z/District);
        for(int j=-1;j<=2;j++){
            int id=(district+j+city.Length)%city.Length;
            int slot=id%full.Length;
            var mesh=crowns[id].sharedMesh;
            if(!crowns[id].gameObject.activeInHierarchy)return false;
            if(mesh==silhouettes[id]){
                if(j<=0)return false;
            }else if(residents[slot]!=id || mesh!=full[slot] ||
                mesh.vertexCount!=clusters[id].Length*4)return false;
        }
        return true;
    }

    void StreamLeaves(int id,float ahead){
        var filter=crowns[id];
        bool visible=ahead<225+Quality*72;
        if(filter.gameObject.activeSelf!=visible)filter.gameObject.SetActive(visible);
        if(!visible)return;
        bool close=ahead<(Quality==2?144:Quality==1?92:55);
        Mesh wanted=silhouettes[id];
        if(close){
            DenseDistricts++;
            int slot=id%full.Length;
            wanted=full[slot];
            if(residents[slot]!=id){
                Leaves(id,wanted,1,1);
                residents[slot]=id;
                Uploads++;
            }
        }
        if(filter.sharedMesh!=wanted)filter.sharedMesh=wanted;
        LeafTriangles+=(int)wanted.GetIndexCount(0)/3;
    }

    void MakeCity(Transform root)
    {
        Material leaves=LeafMaterial();
        for(int i=0;i<full.Length;i++){
            full[i]=new Mesh{name="Streaming canopy "+i};
            full[i].MarkDynamic();
        }
        for(int i=0;i<city.Length;i++){
            Boulevard(i);
            city[i]=Finish("District "+i,root);
            clusters[i]=sprigs.ToArray();
            FullLeafTriangles+=sprigs.Count*2;
            sprigs.Clear();
            var canopyObject=new GameObject("Canopy");
            canopyObject.transform.SetParent(city[i],false);
            crowns[i]=canopyObject.AddComponent<MeshFilter>();
            silhouettes[i]=new Mesh{name="Distant trees"};
            Leaves(i,silhouettes[i],9,2.48f);
            silhouettes[i].UploadMeshData(true);
            crowns[i].sharedMesh=silhouettes[i];
            var canopy=canopyObject.AddComponent<MeshRenderer>();
            canopy.sharedMaterial=leaves;
            canopy.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        }
        for(int i=0;i<2;i++)Hills(i);
        for(int j=0;j<3;j++)
        for(int i=-18;i<=18;i++){
            int key=random.Next(0,45);
            float x=i*23+j*6,z=354+j*24+R(-5,5);
            if((key%5==0||i==-4)&&Abs(i)>1)Office(x,z,R(78,143),22,key,false);
            else Apartment(x,z,random.Next(6,Abs(i)<3?15:24),R(16,22),key,false);
        }
        // Continue the vanishing point past the detailed track pool.
        Box(0,-.46f,330,13.45f,.65f,362,0x746b64);
        for(int i=-1;i<=1;i++)
        for(int s=-1;s<=1;s+=2){
            Box(i*3.2f+s*.75f,.015f,330,.075f,.22f,362,0x8e8075);
            if(i==0)Box(s*6.61f,.24f,330,.26f,.95f,362,0xaca596);
        }
        Box(0,-16,270,790,4,600,0x7d875f);
        Finish("Hills and far skyline",root).GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void MoveCity(float z)
    {
        int district=FloorToInt(z/District);
        DenseDistricts=LeafTriangles=0;
        for(int j=-1;j<city.Length-1;j++){
            int n=district+j;
            int id=(n+city.Length)%city.Length;
            float ahead=District*n-z;
            city[id].localPosition=Vector3.forward*ahead;
            StreamLeaves(id,ahead);
        }
    }
}
