using UnityEngine;
using System;

internal sealed class Route
{
    public const float Roof=3.13f;
    public const float FootRadius=.29f;
    const float RoofHalfWidth=1.32f;
    public const int Length=116;
    public enum Hit { Clear, Brush, Crash }
    public enum Type { Clear, Roofs, Works, Express }
    public struct Plan
    {
        public Type type;
        public int a,b,safe,level,pattern,tempo;
        public float start,trainSpeed;
        // Fast trains sound the horn and enter the scene earlier.
        public float WarningAt=>53f-(trainSpeed-7f)*.5f;
        public float WarningSeconds=>(TrainStart-WarningAt-.85f)/(22f+trainSpeed);
        public bool high,extra,opening;
        public bool Valid(int previous)
        {
            // At a seam the previous exit and the next entry are 21 m apart.
            if(type==Type.Clear)return true;
            if(a==safe||b==safe||a==b||Math.Abs(safe)>1||Math.Abs(a)>1||Math.Abs(b)>1)return false;
            if(type==Type.Roofs && Math.Abs(a-b)!=1)return false;
            float needed=.24f+Math.Abs(safe-previous)*3.2f/15;
            return safe!=previous && Beat(this,0)>=22*needed && start+61<Length &&
                   (type!=Type.Express || (WarningSeconds>=1.6f && WarningAt>45));
        }
    }

    public static Plan Generate(int seed,int index,int previous)
    {
        var rng=new System.Random(unchecked(seed+index*15485863));
        int level=Math.Min(4,index/5);
        // One express per pair after the opening, with a seeded order.
        // Separate random streams keep the speed independent of the lane layout.
        var pair=new System.Random(unchecked(seed+((index-1)/2)*486187739));
        int firstExpress=pair.Next(2);
        var kind=index==0?Type.Roofs:index==1?Type.Express:index==2?Type.Works:
            (index-1)%2==firstExpress?Type.Express:pair.Next(2)==0?Type.Roofs:Type.Works;
        for(int attempt=0;attempt<12;attempt++){
            var t=kind;
            int safe=rng.Next(-1,2);
            if(index>0){
                // Avoid a permanent bypass. Consecutive roof sections must
                // leave opposite outer lanes clear so the two cars stay adjacent.
                if(t==Type.Roofs)safe=previous==0?(safe<0?-1:1):-previous;
                else if(safe==previous)safe=previous==1?-1:previous+1;
            }
            int a=rng.Next(2)==0?(safe==-1?0:-1):(safe==1?0:1);
            if(index==0)a=0;
            else if(t==Type.Roofs && previous!=0)a=previous;
            var p=new Plan{type=t,safe=safe,a=a,b=-a-safe,level=level,start=rng.Next(35,42),
                high=rng.Next(2)==0,extra=rng.Next(5)<=level,opening=index==0};
            if(t==Type.Express){
                p.trainSpeed=rng.Next(4) switch {0=>7,1=>12,2=>17,_=>21};
                p.extra=rng.Next(4)==0;
            }
            // Avoid long strings of one action. Patterns also mirror the slalom.
            p.pattern=rng.Next(8) switch {0=>0,1=>3,2=>12,3=>15,4=>48,5=>51,6=>60,_=>63};
            if(t==Type.Works)p.tempo=rng.Next(4);
            if(p.Valid(previous))return p;
        }
        return new Plan{safe=previous};
    }

    const float TrainStart=116;
    internal const int Rows=6, GateCount=Rows*3+6;
    internal enum Obstacle { Open, Jump, Duck, Block }
    internal readonly struct Hazard
    {
        public readonly int lane;
        public readonly float at,height;
        public readonly Obstacle kind;
        public Hazard(int lane,float at,Obstacle kind,float height=0){
            this.lane=lane;this.at=at;this.kind=kind;this.height=height;
        }
    }

    // Keep successive jump/slide inputs at least 19 m apart (0.86 s at
    // the speed cap). Only shift open slalom turns, never recovery time.
    internal static float Beat(Plan p,int row){
        if(p.type==Type.Works){
            if(row==1 && (p.tempo&1)!=0)return 30;
            if(row==3)return (p.tempo&2)!=0?68:78;
        }
        return 16+row*19;
    }
    // The ground line is traversable without items. In a works zone it weaves
    // one lane at a time, returning to the exit lane before the next section.
    internal static int Guide(Plan p,int row){
        if(p.type!=Type.Works || row<=0 || row>=5)return p.safe;
        int s=p.safe!=0?p.safe:p.a;
        if(p.safe==0){
            if(row==1)return s;
            if(row==3)return (p.pattern&1)==0?-s:s;
            if(row==4 && (p.pattern&2)!=0)return (p.pattern&1)==0?-s:s;
            return 0;
        }
        if(row==2)return (p.pattern&1)==0?-s:s;
        if(row==4 && (p.pattern&2)!=0)return s;
        return 0;
    }
    internal static Hazard HazardAt(Plan p,int index){
        if(p.type==Type.Clear)return default;
        if(index>=Rows*3){
            if(p.type!=Type.Roofs)return default;
            switch(index-Rows*3){
                case 0:return new Hazard(p.a,24,p.opening||!p.high?Obstacle.Jump:Obstacle.Duck);
                case 1:return new Hazard(p.b,46,p.high?Obstacle.Jump:Obstacle.Duck);
                case 2:return new Hazard(p.a,108,p.high?Obstacle.Duck:Obstacle.Jump);
                case 3:return new Hazard(p.a,p.start+22,p.opening||p.high?Obstacle.Duck:Obstacle.Jump,Roof);
                case 4:return new Hazard(p.b,p.start+58,p.opening||p.high?Obstacle.Jump:Obstacle.Duck,Roof);
                case 5:if(!p.opening)return new Hazard(p.b,21,Obstacle.Block);break;
            }
            return default;
        }
        int row=index/3,lane=index%3-1;
        float at=Beat(p,row);
        int target=Guide(p,row);
        // A short breathing space is earned by taking a turn, not by camping
        // in the same lane. Other lanes offer either a different input or a wall.
        int bit=(p.pattern>>row)&1;
        bool duck=((row+bit)%2==1)^p.high;
        Obstacle action=duck?Obstacle.Duck:Obstacle.Jump;
        Obstacle other=duck?Obstacle.Jump:Obstacle.Duck;
        if(p.type==Type.Roofs){
            if(lane!=p.safe)return default;
            // A player leaving the first car can still be descending at this row.
            if(row==3)action=Obstacle.Jump;
            if(p.opening && row==4)return default;
        }else if(p.type==Type.Express){
            if(lane==p.a){
                if(row>=2)return default;
                if(row==1 && p.level<2)return default;
                action=other;
            }else if(lane==p.b){
                if(p.extra && (row==2||row==3))return default;
                if(row==0||row==4+bit)action=Obstacle.Block;
                else if(row==3 && p.level<2)return default;
                else action=other;
            }else if(row==2 && p.level<3)return default;
        }else{
            bool turn=row>0 && Guide(p,row-1)!=target;
            if(lane==target){
                if(turn && (row==1||row==3||(row==4&&p.level<2)))return default;
            }else{
                bool close=turn && lane==Guide(p,row-1);
                if(close || (row==0 && lane==p.b) ||
                   (p.level>=2 && (row+bit)%3==0))action=Obstacle.Block;
                else if(!turn && row==4 && lane==p.a && p.level<2)return default;
                else action=other;
            }
        }
        return new Hazard(lane,at,action);
    }

    sealed class Pool
    {
        public readonly Transform root;
        readonly Transform ramp,first,second,parked;
        public readonly Transform train;
        readonly MeshFilter[] gates=new MeshFilter[GateCount];
        readonly Mesh[] variants;
        public readonly Hazard[] hazards=new Hazard[GateCount];
        public int count;
        public Pool(Yard yard,Transform parent,Mesh[] variants)
        {
            root=new GameObject("Route section").transform; root.SetParent(parent,false);
            ramp=yard.Ramp(root);first=yard.Car(root,24,false);second=yard.Car(root,31,false);
            parked=yard.Car(root,20,false);train=yard.Car(root,19,true);
            // One renderer per potential hazard. The three meshes are shared across all slots.
            this.variants=variants;
            for(int i=0;i<GateCount;i++)gates[i]=yard.CreateGateSlot(root);
        }
        public void Set(Plan p)
        {
            bool roof=p.type==Type.Roofs;
            void Put(Transform t,bool on,int lane,float at){
                t.localPosition=new Vector3(lane*3.2f,0,at);
                t.gameObject.SetActive(on);
            }
            Put(first,roof,p.a,p.start+16);Put(second,roof,p.b,p.start+30);
            Put(ramp,roof,p.a,p.start);
            Put(parked,p.type==Type.Express&&p.extra,p.b,56);
            Put(train,false,p.a,TrainStart);
            count=0;
            for(int i=0;i<GateCount;i++){
                Hazard h=HazardAt(p,i);
                if(h.kind==Obstacle.Open)continue;
                int k=count++;
                while(k>0 && hazards[k-1].at>h.at){hazards[k]=hazards[k-1];k--;}
                hazards[k]=h;
            }
            for(int i=0;i<GateCount;i++){
                var slot=gates[i];
                if(i<count){
                    var hazard=hazards[i];
                    var mesh=variants[(int)hazard.kind-1];
                    if(slot.sharedMesh!=mesh)slot.sharedMesh=mesh;
                    slot.transform.localPosition=new Vector3(hazard.lane*3.2f,hazard.height,hazard.at);
                }
                if(slot.gameObject.activeSelf!=(i<count))slot.gameObject.SetActive(i<count);
            }
        }
    }
    internal int DrawRange {get;set;}=210;
    internal int DrawSections {get;private set;}
    readonly Pool[] pools=new Pool[4];
    readonly Plan[] plans=new Plan[4];
    readonly AudioSource horn;
    public int Seed {get;private set;}
    public int Index {get;private set;}
    internal bool ExpressActive=>approaching;
    internal float ExpressZ=>train-Position;
    internal Transform ActiveExpress=>pools[Index%4].train;
    public Plan Current=>plans[Index%4];
    public Plan Next=>plans[(Index+1)%4];
    public float Position {get;private set;}
    public string CrashReason {get;private set;}
    float train,last;
    bool approaching;
    public Route(Yard yard,Transform root)
    {
        Mesh[] variants={yard.Gate(false),yard.Gate(true),yard.Barricade()};
        for(int i=0;i<pools.Length;i++)pools[i]=new Pool(yard,root,variants);
        horn=root.gameObject.AddComponent<AudioSource>();
        var samples=new float[24000];
        for(int i=0;i<samples.Length;i++){
            float t=i/24000f;
            samples[i]=.105f*(Mathf.Sin(2*Mathf.PI*311*t)+Mathf.Sin(2*Mathf.PI*392*t)+.32f*Mathf.Sin(2*Mathf.PI*622*t))*Mathf.Clamp01(t*16)*Mathf.Clamp01((1-t)*4);
        }
        horn.clip=AudioClip.Create("Approach",samples.Length,1,24000,false);
        horn.clip.SetData(samples,0);
        Reset();
    }
    void Fill(int n){
        int slot=n%4;
        plans[slot]=Generate(Seed,n,n==0?0:plans[(n-1)%4].safe);
        pools[slot].Set(plans[slot]);
    }
    internal float Gain {set=>horn.volume=value;}
    public void Pause(bool pause){if(pause)horn.Pause();else horn.UnPause();}
    public void Reset(int? seed=null){
        Seed=seed??Guid.NewGuid().GetHashCode();
        Position=last=0;Index=0;train=TrainStart;approaching=false;horn.Stop();
        for(int n=0;n<4;n++)Fill(n);
        Place();
    }
    public void Tick(float advance,float dt,bool mute,float runnerX){
        last=Position;
        Position+=advance;
        if(Position>=Length){
            Position-=Length;last-=Length;
            Index++;Fill(Index+3);train=TrainStart;approaching=false;
        }
        if(Current.type==Type.Express && Position>=Current.WarningAt){
            var car=pools[Index%4].train;
            if(!approaching){
                approaching=true;car.gameObject.SetActive(true);
                if(!mute){
                    horn.pitch=.88f+.02f*Current.trainSpeed;
                    horn.panStereo=Mathf.Clamp((Current.a*3.2f-runnerX)*.17f,-.74f,.74f);
                    horn.Play();
                }
            }
            train-=Current.trainSpeed*dt;
            car.localPosition=new Vector3(Current.a*3.2f,0,train);
        }
    }
    public void Place(){
        DrawSections=0;
        for(int j=0;j<pools.Length;j++){
            float z=j*Length-Position;
            var root=pools[(Index+j)%4].root;
            bool visible=z<=DrawRange;
            if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
            if(visible){
                root.localPosition=Vector3.forward*z;
                DrawSections++;
            }
        }
    }
    public float Floor(float x, bool onTop=false){
        var p=Current;
        if(p.type!=Type.Roofs)return 0;
        float z=Position-p.start;
        // A foot can still touch the roof while its centre crosses the narrow gap.
        // Do not extend the ramp or grant support to someone beside the car.
        float reach=RoofHalfWidth+(onTop?FootRadius:0);
        if(Mathf.Abs(x-p.b*3.2f)<=reach && z>=30 && z<=61)return Roof;
        if(Mathf.Abs(x-p.a*3.2f)<=(z>=16?reach:RoofHalfWidth) && z>=0 && z<=40)return Roof*Mathf.Min(1,z/16);
        return 0;
    }
    public bool CanFinishStride(float x,int target){
        // A lane change begun just before the trailing edge takes at most
        // half a lane to reach the second roof. Require a real landing surface.
        var p=Current;
        float gap=Mathf.Abs(x-target*3.2f);
        return p.type==Type.Roofs && target==p.b && Position>=p.start+40 &&
               Position<=p.start+43 && gap<=3.2f && gap>RoofHalfWidth+FootRadius;
    }
    public string Hint(int lane,float speed,float y,bool grounded){
        var p=Current;
        float z=Position-p.start;
        if(p.type==Type.Express && lane==p.a && approaching && train>Position)
            return p.trainSpeed>=17?"高速列车   立即换道":"列车接近   及时换道";
        if(p.type==Type.Express && p.extra && lane==p.b && Position<56 && 56-Position<speed*1.15f)
            return p.safe>lane?"向右换道":"向左换道";
        if(p.type==Type.Roofs && lane==p.a && y>2.9f && z>=25 && z<39)
            return z<30?(p.b>p.a?"下个车顶在右侧":"下个车顶在左侧"):
                (p.b>p.a?"向右转移到车顶":"向左转移到车顶");
        for(int n=0;n<2;n++){
            var pool=pools[(Index+n)%4];
            for(int i=0;i<pool.count;i++){
                var h=pool.hazards[i];
                float gap=h.at+n*Length-Position;
                if(gap>speed*1.34f)break;
                if(gap<=0 || h.lane!=lane)continue;
                if(h.height>0 && y<.1f && h.lane!=p.a)continue;
                if(h.kind==Obstacle.Block){
                    var plan=plans[(Index+n)%4];
                    int row=0;
                    while(row<Rows-1 && h.at>=Beat(plan,row+1))row++;
                    int escape=Guide(plan,row);
                    if(Mathf.Abs(escape-lane)==2)return escape>lane?"连续向右换道两次":"连续向左换道两次";
                    return escape>lane?"向右换道":"向左换道";
                }
                bool high=h.kind==Obstacle.Duck;
                if(gap>speed*(high?.53f:.59f))return high?"前方限高":"前方有矮栏";
                return high?"滑铲通过":"跳跃通过";
            }
        }
        return null;
    }
    public static Hit Gate(bool high,float feet,float slide,float edge){
        if(high && feet>=2.585f)return Hit.Clear;
        float overlap=high?feet+1.85f-slide*.98f-1.225f:.825f-feet;
        if(edge>=1.55f || (overlap<=0 && (edge<.83f||!high)))return Hit.Clear;
        return edge>1.28f || (overlap>0 && overlap<.3f)?Hit.Brush:Hit.Crash;
    }
    public Hit Check(float x,float y,float slide,out int wall){
        wall=99;
        var p=Current;
        var pool=pools[Index%4];
        for(int i=0;i<pool.count;i++){
            var h=pool.hazards[i];
            if(Position<h.at)break;
            if(last>=h.at)continue;
            float edge=Mathf.Abs(x-h.lane*3.2f);
            bool high=h.kind==Obstacle.Duck;
            bool block=h.kind==Obstacle.Block;
            var contact=block?(edge>=1.55f?Hit.Clear:edge>1.28f?Hit.Brush:Hit.Crash):
                Gate(high,y-h.height,slide,edge);
            if(contact!=Hit.Clear){
                CrashReason=block?"Closed track   /   Change lane":high?"Overhead gate   /   Slide under":"Low barrier   /   Jump over";
                return contact;
            }
        }
        Hit Car(float start,float end,int lane,bool moving){
            if(Position<start-.85f || Position>end || (!moving && y>=Roof-.02f))return Hit.Clear;
            CrashReason=moving?"Oncoming train   /   Change lane":"Parked train   /   Change lane";
            float dx=Mathf.Abs(x-lane*3.2f);
            return dx>=1.65f?Hit.Clear:dx<1.35f?Hit.Crash:Hit.Brush;
        }
        if(p.type==Type.Express){
            wall=p.b;
            var parked=p.extra?Car(56,76,p.b,false):Hit.Clear;
            if(parked!=Hit.Clear)return parked;
            wall=p.a;
            return approaching?Car(train,train+19,p.a,true):Hit.Clear;
        }
        if(p.type!=Type.Roofs)return Hit.Clear;
        wall=p.b;
        var hit=Car(p.start+30,p.start+61,p.b,false);
        if(hit!=Hit.Clear)return hit;
        wall=p.a;
        float z=Position-p.start;
        if(z>=16)return Car(p.start+16,p.start+40,p.a,false);
        if(z>0 && Mathf.Abs(x-p.a*3.2f)<1.65f && y+.12f<z*Roof/16)return Hit.Brush;
        return Hit.Clear;
    }
}
