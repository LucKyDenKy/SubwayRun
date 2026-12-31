using UnityEngine;
using static UnityEngine.Mathf;

// Visual and acoustic state sampled by the motor, never fed back into collision.
internal sealed class Stride
{
    public float Cycle,Lean,Air,Reach,Impact,Effort,Skid;
    public int Footfalls,Landings;
    public float Touchdown { get; private set; }
    float cooldown,settle;
    public void Reset(){
        Cycle=Lean=Air=Reach=Impact=Effort=Skid=cooldown=settle=Touchdown=0;
        Footfalls=Landings=0;
    }

    public void Advance(float dt,float speed,float lateral,bool grounded,float descent,float velocity,float slide){
        Effort=MoveTowards(Effort,InverseLerp(9.5f,22,speed),dt*2);
        Lean=Lerp(Lean,lateral,1-Exp(-dt*13));
        Air=MoveTowards(Air,grounded?0:1,dt*(grounded?8:6));
        Reach=MoveTowards(Reach,grounded?0:Clamp(velocity/7,-1,1),dt*9);
        Skid=SmoothStep(0,1,slide);
        cooldown-=dt;
        Touchdown=0;
        if(descent>2){
            Landings++;
            Touchdown=InverseLerp(1,12,descent);
            settle=Touchdown;
            cooldown=.16f;
        }
        // Compress on contact then recover, with a smaller counter-motion.
        Impact+=dt*(settle-Impact)*26;
        settle=Max(0,settle-dt*6);
        float old=Cycle;
        Cycle=Repeat(Cycle+dt*Lerp(9.5f,13,Effort)*(1-.82f*Air)*(1-.78f*Skid),2*PI);
        if((Cycle<old || (old<PI && Cycle>=PI)) && grounded && slide<.05f && cooldown<=0){
            Footfalls++;
            cooldown=.12f;
        }
    }
    public float Lens=71,Strength=1;
    public void CameraPose(Camera view,Vector3 eye,bool bob,float scrape){
        float run=(1-Air)*(1-Skid);
        float pitch=2.7f-1.5f*Skid,roll=0;
        float baseY=eye.y,basePitch=pitch;
        if(bob){
            eye.y-=.108f*Impact+.019f*Cos(2*Cycle)*run;
            eye.y+=.03f*Sin(52*scrape)*InverseLerp(.58f,1,scrape);
            eye.x+=.016f*Sin(Cycle)*run;
            roll=-1.85f*Lean+.32f*Sin(Cycle)*run+1.15f*Skid;
            pitch+=1.85f*Impact-.95f*Reach+.15f*Sin(Cycle*2)*run;
        }
        eye.y=Lerp(baseY,eye.y,Strength);
        eye.x*=Strength;
        pitch=Lerp(basePitch,pitch,Strength);
        roll*=Strength;
        view.fieldOfView=Lens+(bob?(3.1f*Effort+1.4f*Skid)*Strength:0);
        view.transform.SetPositionAndRotation(eye,Quaternion.Euler(pitch,0,roll));
    }
    public void Arms(Transform[] hands){
        for(int i=0;i<2;i++){
            int s=i*2-1;
            float run=(1-Air)*(1-Skid);
            float drive=s*Sin(Cycle)*(1+.16f*Effort)*run;
            float lift=s*Sin(Cycle-.36f)*run;
            // The leading arm reaches forward while the other braces at the hip.
            float across=Lean*s;
            Vector3 pos=new(s*(.279f-.068f*drive+.037f*Air+.026f*Impact)-Lean*.024f,
                -.268f+.059f*lift+.012f*drive*drive+.045f*Air+.038f*s*Reach-.045f*Impact+.02f*across,
                .448f+.084f*drive+.047f*Air+.043f*s*Reach+.02f*Impact);
            var slidePose=s>0?new Vector3(.29f,-.29f,.56f):new Vector3(-.36f,-.295f,.49f);
            var q=Quaternion.Euler(-8-10*lift+12*Impact+9*Reach,-s*(15+7*drive),-s*(32+9*drive+13*Air)+6*Lean);
            var brace=Quaternion.Euler(s>0?11:23,-s*(s>0?26:9),s>0?-69:18);
            hands[i].SetLocalPositionAndRotation(Vector3.Lerp(pos,slidePose,Skid),Quaternion.Slerp(q,brace,Skid));
        }
    }
}
