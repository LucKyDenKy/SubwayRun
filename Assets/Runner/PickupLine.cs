using UnityEngine;

// Keep only the current and next section alive. Each mesh is shared by every copy.
internal sealed class PickupLine
{
    struct Drop
    {
        public Vector3 point;
        public Prize kind;
        public Transform mesh;
        public bool gone,pulling;
    }

    sealed class Section
    {
        public readonly Drop[] drops=new Drop[48];
        readonly Transform[] coins=new Transform[44];
        readonly Transform[] powers=new Transform[3];
        public int count;
        int used;
        public Section(Transform[] source,Transform root){
            for(int i=0;i<coins.Length;i++)coins[i]=Object.Instantiate(source[0],root);
            for(int i=0;i<powers.Length;i++)powers[i]=Object.Instantiate(source[i+1],root);
        }

        public void Build(Route.Plan p,int index){
            for(int i=0;i<count;i++)drops[i].mesh.gameObject.SetActive(false);
            count=used=0;
            void Add(int lane,float z,float height=1.02f,Prize type=Prize.Coin){
                var t=type==Prize.Coin?coins[used++]:powers[(int)type-1];
                if(type!=Prize.Coin)height+=.45f;
                drops[count++]=new Drop {kind=type,point=new Vector3(lane*3.2f,height,z),mesh=t};
            }

            // Arc over the rail, tuck below the beam, or draw a flat lane change.
            void Trail(Route.Hazard h,int lane,float z,int half){
                for(int j=-half;j<=half;j++){
                    float t=(float)j/half;
                    float y=h.kind==Route.Obstacle.Duck?.61f:
                        h.kind==Route.Obstacle.Jump?2.37f-1.28f*t*t:1.02f;
                    Add(lane,z+j*2.22f,h.height+y);
                }
            }
            bool roof=p.type==Route.Type.Roofs;
            for(int row=0;row<Route.Rows;row++){
                int lane=Route.Guide(p,row);
                var h=Route.HazardAt(p,row*3+lane+1);
                float z=Route.Beat(p,row);
                Trail(h,lane,z,roof?1:2);
                if(!roof && row>0 && Route.Guide(p,row-1)!=lane){
                    float gap=z-Route.Beat(p,row-1);
                    if(gap>=18)Add(lane,z-9);
                    Add(lane,z-6.7f);
                }
            }
            if(!p.opening){
                var power=roof?Prize.Magnet:(Prize)(1+(index%3));
                Add(Route.Guide(p,1),42,1.03f,power);
            }
            if(!roof)return;
            for(int j=0;j<3;j++)Add(p.a,5+j*2.55f);
            if(p.opening)Add(p.a,14,1.13f,Prize.Magnet);
            Trail(Route.HazardAt(p,18),p.a,24,2);
            for(int j=0;j<4;j++)Add(p.a,p.start+j*3.1f,1.02f+Route.Roof*j*3.1f/16);
            // Take the multiplier before a full-speed player starts the roof slide.
            Add(p.a,p.start+11.8f,Route.Roof*11.8f/16+.94f,Prize.Double);
            Add(p.a,p.start+15.8f,Route.Roof+.65f);
            Trail(Route.HazardAt(p,21),p.a,p.start+22,1);
            Add(p.a,p.start+27.5f,Route.Roof+1.02f);
            for(int j=0;j<5;j++)Add(p.b,p.start+33+j*2.6f,Route.Roof+1.02f);
            Add(p.b,p.start+48,Route.Roof+1.12f,Prize.Shield);
            Trail(Route.HazardAt(p,22),p.b,p.start+58,1);
        }
    }

    readonly Section[] sections=new Section[2];
    readonly AudioSource sound;
    readonly AudioClip[] notes=new AudioClip[6];
    readonly bool silent;
    int seed,index=-1;
    public PickupLine(Yard yard,Transform root,bool mute)
    {
        var templates=new Transform[4];
        for(int i=0;i<4;i++){
            templates[i]=yard.Medal((Prize)i,root);
            templates[i].gameObject.SetActive(false);
        }
        for(int i=0;i<2;i++)sections[i]=new Section(templates,root);
        silent=mute;
        sound=root.gameObject.AddComponent<AudioSource>();
        float[] hz={784,988,1175,1319,660,220};
        for(int n=0;n<hz.Length;n++){
            float[] data=new float[n<4?3600:8400];
            for(int i=0;i<data.Length;i++){
                float t=i/24000f;
                float pitch=hz[n]*(n==4?1+t:n==5?1-.8f*t:1);
                float a=t*pitch*Mathf.PI*2;
                data[i]=.065f*Mathf.Min(1,t*140)*Mathf.Exp(-(n<4?32:16)*t)*(Mathf.Sin(a)+.35f*Mathf.Sin(2*a));
            }
            notes[n]=AudioClip.Create("Pickup "+n,data.Length,1,24000,false);
            notes[n].SetData(data,0);
        }
    }
    internal float Gain {set=>sound.volume=value;}
    public void Pause(bool paused){if(paused)sound.Pause();else sound.UnPause();}
    public void ShieldBreak(){if(!silent)sound.PlayOneShot(notes[5]);}
    public void Reset(){index=-1;sound.Stop();}
    void Sync(Route route){
        int n=route.Index;
        if(index==n && route.Seed==seed)return;
        if(index+1!=n || index<0 || route.Seed!=seed)sections[n%2].Build(route.Current,n);
        sections[1-n%2].Build(route.Next,n+1);
        seed=route.Seed;index=n;
    }

    public void Tick(Route route,RunRewards run,float x,float feet,float slide){
        Sync(route);
        var section=sections[index%2];
        for(int i=0;i<section.count;i++){
            ref Drop item=ref section.drops[i];
            if(item.gone)continue;
            float z=item.point.z-route.Position;
            if(z>8)continue;
            if(z<-.45f){item.gone=true;continue;}
            if(run.Magnet>0 && item.kind==Prize.Coin)item.pulling=true;
            if(z>.65f)continue;
            float dy=item.point.y-feet;
            if(!item.pulling && (Mathf.Abs(item.point.x-x)>.76f || dy<-.22f || dy>1.92f-slide*.86f))continue;
            item.gone=true;
            run.Collect(item.kind);
            if(!silent)sound.PlayOneShot(notes[item.kind==Prize.Coin?run.Coins%4:4],item.kind==Prize.Coin?.70f:1f);
        }
    }

    public void Pose(Route route,RunRewards run,float x,float feet,float slide){
        Sync(route);
        for(int offset=0;offset<=1;offset++){
            var section=sections[(index+offset)%2];
            for(int i=0;i<section.count;i++){
                ref Drop item=ref section.drops[i];
                Vector3 p=item.point;
                p.z+=offset*Route.Length-route.Position;
                bool visible=!item.gone && p.z>0 && p.z<82;
                var t=item.mesh;
                if(t.gameObject.activeSelf!=visible)t.gameObject.SetActive(visible);
                if(!visible)continue;
                float phase=run.Clock*4+item.point.z*.26f;
                bool coin=item.kind==Prize.Coin;
                if(item.pulling){
                    float pull=Mathf.SmoothStep(0,1,(8-p.z)/7.35f);
                    p.x=Mathf.Lerp(p.x,x,pull);
                    p.y=Mathf.Lerp(p.y,feet+.83f-slide*.44f,pull)+.42f*Mathf.Sin(pull*Mathf.PI);
                }
                p.y+=Mathf.Sin(phase)*(coin?.046f:.092f);
                t.localPosition=p;
                t.localRotation=Quaternion.Euler(0,coin?phase*34:Mathf.Sin(phase)*16,0);
                float approach=Mathf.Clamp01((p.z-.35f)/(coin?2.15f:3.35f));
                t.localScale=Vector3.one*(Mathf.SmoothStep(0,1,(82-p.z)/15)*approach);
            }
        }
    }
}
