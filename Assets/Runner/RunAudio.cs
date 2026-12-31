using UnityEngine;
using static UnityEngine.Mathf;

internal sealed class RunAudio
{
    readonly AudioSource wind,wheels,sole,cloth;
    readonly AudioClip[] contacts=new AudioClip[4];
    readonly AudioClip scuff;
    public float Gain=1;
    public bool Ready=>wind.clip && wheels.clip && wheels.spatialBlend==1 && wind.clip.channels==2 && wheels.clip.channels==1;
    public bool Running=>wind.isPlaying;
    public float WheelLevel=>wheels.volume;
    public Vector3 WheelPoint=>wheels.transform.position;
    public float WindLevel=>wind.volume;
    public RunAudio(Transform root){
        AudioSource Source(string label){
            var go=new GameObject(label);
            go.transform.SetParent(root,false);
            var source=go.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.dopplerLevel=0; // Moving origin. Relative speed is applied explicitly.
            return source;
        }
        wind=Source("Headwind");
        wheels=Source("Passing bogies");
        sole=Source("Foot contact");
        cloth=Source("Slide friction");
        wind.clip=Resources.Load<AudioClip>("Airflow");
        wheels.clip=Resources.Load<AudioClip>("Wheelset");
        wind.loop=wheels.loop=true;
        wheels.spatialBlend=1;
        wheels.rolloffMode=AudioRolloffMode.Linear;
        wheels.minDistance=5;
        wheels.maxDistance=80;
        wheels.spread=24;
        for(int i=0;i<4;i++)contacts[i]=Contact(i%2==1,i>=2);
        scuff=Friction();
        Stop();
    }
    // Damped sole strike, secondary toe contact and ground resonance.
    static AudioClip Contact(bool metal,bool landing){
        int count=landing?12288:6720;
        float[] data=new float[count];
        var rng=new System.Random(metal?43:26);
        float low=0;
        for(int i=0;i<count;i++){
            float t=i/24000f;
            float grit=(float)rng.NextDouble()*2-1;
            low+=.22f*(grit-low);
            float body=Sin(2*PI*t*((landing?67:93)+32*Exp(-35*t)));
            float toe=Max(0,t-.047f);
            float tap=Sin(2*PI*(metal?810:430)*toe)*Exp(-65*toe);
            float ring=metal?.13f*(Sin(2*PI*287*t)+.48f*Sin(2*PI*487*t))*Exp(-16*t):0;
            data[i]=Min(1,t*550)*((.38f*body+.49f*low)*Exp(-(landing?17:31)*t)
                +.14f*grit*Exp(-62*t)+.11f*tap+ring);
        }
        return Make(metal?"Steel contact":"Ballast contact",data);
    }
    static AudioClip Friction(){
        var data=new float[18720];
        var rng=new System.Random(51);
        float a=0,b=0,clothBody=0;
        for(int i=0;i<data.Length;i++){
            float t=i/24000f;
            a+=.32f*((float)rng.NextDouble()*2-1-a);
            b+=.07f*(a-b);
            clothBody+=.034f*(b-clothBody);
            float catchEdge=Exp(-22*Abs(t-.055f))+.65f*Exp(-28*Abs(t-.48f));
            float rub=(b-clothBody)*1.35f+(a-b)*(.13f+.25f*catchEdge);
            data[i]=rub*Min(1,t*32)*Clamp01((.74f-t)*5)*(.55f+.1f*Sin(39*t)+.33f*catchEdge);
        }
        return Make("Slide",data);
    }
    static AudioClip Make(string name,float[] samples){
        var clip=AudioClip.Create(name,samples.Length,1,24000,false);
        clip.SetData(samples,0);
        return clip;
    }
    public void Stop(){
        wind.Stop();wheels.Stop();sole.Stop();cloth.Stop();
        wheels.volume=wind.volume=0;
    }
    public void Pause(bool pause){
        void Toggle(AudioSource s){if(pause)s.Pause();else s.UnPause();}
        Toggle(wind);Toggle(wheels);Toggle(sole);Toggle(cloth);
    }
    public void Step(int count,bool metal,float landing,float effort){
        bool heavy=landing>0;
        sole.volume=Gain;
        sole.panStereo=heavy?0:(count%2==0?.15f:-.15f);
        sole.pitch=.93f+.03f*(count*7%5)+.07f*effort;
        sole.PlayOneShot(contacts[(metal?1:0)+(heavy?2:0)],heavy?.23f+.4f*landing:.19f+.05f*effort);
    }
    public void Slide()=>cloth.PlayOneShot(scuff,.29f*Gain);
    public void Mix(Route route,Stride motion,float speed,float x,float dt){
        float effort=motion.Effort;
        wind.pitch=.84f+.29f*effort-.11f*motion.Skid;
        wind.volume=Gain*(.062f+.115f*effort+.035f*motion.Air+.023f*Abs(motion.Lean))*(1-.33f*motion.Skid);
        if(!wind.isPlaying)wind.Play();
        float level=0;
        if(route.ExpressActive){
            float front=route.ExpressZ;
            float dx=route.Current.a*3.2f-x;
            float relative=speed+route.Current.trainSpeed;
            // Follow the nearest rolling wheel along the 19 m carriage.
            float z=Clamp(0,front+1.6f,front+17.4f);
            wheels.transform.position=new Vector3(x+dx,.64f,z);
            float range=Sqrt(z*z+dx*dx);
            float radial=z/Max(1,range);
            wheels.pitch=(.82f+route.Current.trainSpeed*.018f)*343/(343-relative*radial);
            level=1/(1+range*range*.008f);
            wind.volume*=1-.52f*level;
        }
        wheels.volume=MoveTowards(wheels.volume,level*Gain,dt*7);
        if(wheels.volume>.0001f){
            if(!wheels.isPlaying){
                // Align the louder portion of the wheel recording with the pass.
                float arrival=Max(0,route.ExpressZ)/(speed+route.Current.trainSpeed);
                wheels.time=Repeat(3.22f-arrival*wheels.pitch,wheels.clip.length);
                wheels.Play();
            }
        }
        else if(wheels.isPlaying)wheels.Stop();
    }
}
