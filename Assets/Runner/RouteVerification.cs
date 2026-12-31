using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class RouteVerification : MonoBehaviour
{
    Keyboard keyboard;
    int failures;
    IEnumerator Press(Key key)
    {
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
        yield return null;
        Check(keyboard[key].wasPressedThisFrame,"input "+key);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
    }
    void Check(bool valid,string name)
    {
        Debug.Log("Route test "+name+" "+(valid?"PASS":"FAIL"));
        if(!valid)failures++;
    }

    void VerifyRewards(){
        var run=new RunRewards();
        run.Collect(Prize.Double);
        run.Collect(Prize.Magnet);
        run.Advance(100,10);
        for(int i=0;i<5;i++)run.Collect(Prize.Coin);
        Check(run.Score==300 && run.Coins==5 && run.Bonus==150,"double 100m plus five coins");
        run.Advance(100,5);
        Check(run.Magnet==0 && run.Double==5,"independent timers");
        run.Advance(100,5);
        run.Advance(101,1);
        Check(run.Score==301 && run.Double==0,"double expires");
        run.Collect(Prize.Shield);
        Check(!run.Absorb(Route.Hit.Brush) && run.Shield,"shield kept on scrape");
        Check(run.Absorb(Route.Hit.Crash) && !run.Shield && run.Protection==3,"shield consumed");
        run.Advance(101,2.98f);
        Check(run.Absorb(Route.Hit.Crash),"protection covers additional crash");
        run.Advance(101,.03f);
        Check(!run.Absorb(Route.Hit.Crash),"protection expires");
        // Test a real file without touching the player's profile.
        string file=System.IO.Path.Combine(Application.temporaryCachePath,"score-test-"+System.Guid.NewGuid()+".json");
        try{
            var store=new ScoreBook(file);
            store.Finish(run,101);
            store.Finish(run,101);
            run.Reset();
            store.Begin();
            run.Collect(Prize.Coin);
            store.Finish(run,2);
            var saved=new ScoreBook(file).Record;
            Check(saved.bestScore==301 && saved.balance==6 && saved.runs==2 && saved.bestMetres==101,
                "save reload and idempotent settlement");
        }finally{
            System.IO.File.Delete(file);
            System.IO.File.Delete(file+".bak");
        }
    }

    // Probe bare shell triangles, ignoring overlaid windows and doors. Rays hit
    // the flat side between y=.93 and 2.68, outside the bogies and gangways.
    static bool SolidSides(Mesh mesh,int length)
    {
        var verts=mesh.vertices;
        var triangles=mesh.triangles;
        float Cross(Vector3 a,Vector3 b)=>a.y*b.z-a.z*b.y;
        for(int side=-1;side<=1;side+=2){
            var faces=new System.Collections.Generic.List<(Vector3 a,Vector3 b,Vector3 c)>();
            bool ShellPoint(Vector3 p)=>Mathf.Abs(p.x-side*1.32f)<.0001f;
            for(int i=0;i<triangles.Length;i+=3){
                Vector3 a=verts[triangles[i]],b=verts[triangles[i+1]],c=verts[triangles[i+2]];
                if(ShellPoint(a)&&ShellPoint(b)&&ShellPoint(c)&&side*Cross(b-a,c-a)>.001f)
                    faces.Add((a,b,c));
            }
            for(float z=1.56f;z<length-.1f;z+=.38f){
                if(length>22 && z>=length*.51f && z<=length*.51f+.41f)continue;
                for(float y=.96f;y<2.68f;y+=.061f){
                    Vector3 p=new(0,y,z);
                    bool covered=false;
                    foreach(var (a,b,c) in faces){
                        if(side*Cross(b-a,p-a)<-.00001f || side*Cross(c-b,p-b)<-.00001f ||
                           side*Cross(a-c,p-c)<-.00001f)continue;
                        covered=true; break;
                    }
                    if(!covered)return false;
                }
            }
        }
        return true;
    }

    void VerifyMetro(TrainingRun r)
    {
        var unique=new System.Collections.Generic.HashSet<Mesh>();
        foreach(var f in r.GetComponentsInChildren<MeshFilter>(true)){
            if(f.name!="Metro"||!unique.Add(f.sharedMesh))continue;
            int metres=Mathf.RoundToInt(f.sharedMesh.bounds.max.z);
            Check(SolidSides(f.sharedMesh,metres),"continuous sides "+metres+"m");
        }
        Check(unique.Count==4,"four shared metro meshes");
    }

    // Optional player-only visual inspection. Use the same train and camera as the run.
    bool Inspect=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-metroShots")>=0;
    IEnumerator Picture(string name)
    {
        yield return new WaitForEndOfFrame();
        var capture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        capture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"..","metro-"+name+".png"),capture.EncodeToPNG());
        Destroy(capture);
    }
    // Independent driver: issue one discrete input at a time and wait for the
    // actual runner to land. No teleporting, immunity, or bypass of the hit tests.
    sealed class Driver
    {
        int lastAction=-1;
        float refractory;
        public int shifts,jumps,slides;
        public void Tick(TrainingRun r,bool sprint,int? overrideLane=null)
        {
            const float dt=.008f;
            var track=r.Track;
            var p=track.Current;
            int lane=r.Lane;
            refractory-=dt;
            float speed=sprint?22:r.Speed;
            for(int row=0;row<Route.Rows;row++){
                float gap=Route.Beat(p,row)-track.Position;
                if(gap<=0)continue;
                int target=Route.Guide(p,row);
                if(gap<=speed*.57f && lane!=target && refractory<=0 && !overrideLane.HasValue){
                    lane+=System.Math.Sign(target-lane);
                    shifts++;refractory=.196f;
                }
                int id=track.Index*Route.Rows+row;
                if(id!=lastAction && gap<=speed*.38f && !overrideLane.HasValue){
                    lastAction=id;
                    var h=Route.HazardAt(p,row*3+target+1);
                    if(h.kind==Route.Obstacle.Jump){r.QueueMove(false);jumps++;}
                    if(h.kind==Route.Obstacle.Duck){r.QueueMove(true);slides++;}
                }
                break;
            }
            r.AutoStep(overrideLane??lane,sprint,dt);
        }
    }

    IEnumerator InspectMetro(TrainingRun r)
    {
        var track=r.Track;
        int seed=1;
        for(;seed<1000;seed++){
            var opening=Route.Generate(seed,0,0);
            var p=Route.Generate(seed,1,opening.safe);
            if(p.a==0 && p.safe==-1 && !p.extra)break;
        }
        r.Restart();track.Reset(seed);
        var demo=new Driver();
        var car=track.ActiveExpress;
        for(int i=0;i<4000&&!r.Ended;i++){
            demo.Tick(r,false);
            if(track.Index==1){
                car=track.ActiveExpress;
                if(car.gameObject.activeInHierarchy && car.localPosition.z-track.Position<4.15f)break;
            }
        }
        r.RenderTestPose();
        Check(track.Index==1 && !r.Ended && car.gameObject.activeInHierarchy && Mathf.Abs(car.position.z-4.1f)<.3f,"approach pose");
        var cam=Camera.main;
        r.Sound.Mix(track,r.Movement,r.Speed,r.Lane*3.2f,.15f);
        float nearGain=r.Sound.WheelLevel;
        Check(r.Sound.WheelPoint.z>0 && r.Sound.WheelPoint.x>cam.transform.position.x &&
            nearGain>.4f,"train spatial source ahead to right");
        yield return Picture("approach");
        float fov=cam.fieldOfView;
        var gloves=cam.GetComponentsInChildren<MeshRenderer>();
        foreach(var glove in gloves)glove.enabled=false;
        cam.fieldOfView=32;
        cam.transform.position=car.position+new Vector3(-4.69f,1.61f,-6.34f);
        cam.transform.LookAt(car.position+new Vector3(0,1.68f,2.29f));
        yield return Picture("exterior");
        cam.fieldOfView=49;
        cam.transform.position=car.position+new Vector3(0,1.67f,-3.85f);
        cam.transform.LookAt(car.position+new Vector3(0,1.68f,0));
        yield return Picture("front");
        cam.fieldOfView=fov;
        foreach(var glove in gloves)glove.enabled=true;
        while(!r.Ended && track.Index==1 && track.ExpressZ>-25)demo.Tick(r,false);
        r.Sound.Mix(track,r.Movement,r.Speed,r.Lane*3.2f,.15f);
        Check(r.Sound.WheelPoint.z<0 && r.Sound.WheelLevel<nearGain,"wheel source behind listener and attenuated");
        r.Restart();track.Reset(seed);
        while(!r.Ended && r.Distance<19.5f)r.AutoStep(0,false,.008f);
        r.Jump();
        int count=r.Movement.Footfalls;
        while(!r.Ended && r.Distance<23)r.AutoStep(0,false,.008f);
        r.RenderTestPose();
        Check(r.Movement.Air>.99f && count==r.Movement.Footfalls,"airborne gesture with no footfalls");
        yield return Picture("jump");
        while(!r.Ended && r.Movement.Landings==0 && r.Distance<31)r.AutoStep(0,false,.008f);
        for(int i=0;i<8;i++)r.AutoStep(0,false,.008f);
        r.RenderTestPose();
        Check(r.Movement.Landings==1 && r.Movement.Impact>.25f && cam.transform.position.y<1.64f,"single landing compression");
        yield return Picture("landing");
        while(!r.Ended && r.Distance<track.Current.start+2)r.AutoStep(0,false,.008f);
        r.RenderTestPose();
        Check(!r.Ended && r.Height>.3f,"ramp surface pose");
        yield return Picture("ramp");
        while(!r.Ended && r.Distance<track.Current.start+12)r.AutoStep(0,false,.008f);
        r.RenderTestPose();
        yield return Picture("overhead");
        while(!r.Ended && r.Distance<track.Current.start+18)r.AutoStep(0,false,.008f);
        r.QueueMove(true);
        while(!r.Ended && r.Distance<track.Current.start+20)r.AutoStep(0,false,.008f);
        r.RenderTestPose();
        Check(!r.Ended && r.Movement.Skid>.99f && cam.transform.position.y-Route.Roof<.75f,"roof slide gesture");
        yield return Picture("slide");
        r.Restart();track.Reset(2147);
        var slalom=new Driver();
        while(!r.Ended && r.Distance<241)slalom.Tick(r,true);
        r.RenderTestPose();
        Check(!r.Ended && track.Index==2 && r.Brushes==0,"slalom preview");
        yield return Picture("slalom");
        r.Restart();
    }

    // Film the actual controller using fixed simulation steps and real audio time.
    IEnumerator Preview(TrainingRun r){
        var track=r.Track;
        int seed=1;
        for(;seed<2000;seed++){
            var a=Route.Generate(seed,0,0);
            var b=Route.Generate(seed,1,a.safe);
            if(a.b==1 && b.a==0 && b.safe==-1 && !b.extra && b.trainSpeed>=12)break;
        }
        r.enabled=false;
        var tap=Camera.main.gameObject.AddComponent<ListenerCapture>();
        var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        var end=new WaitForEndOfFrame();
        string dir=System.IO.Path.Combine(Application.dataPath,"..","Preview");
        System.IO.Directory.CreateDirectory(dir);
        yield return new WaitForSeconds(.4f);
        r.Restart();track.Reset(seed);
        r.Preview=true;
        var pilot=new Driver();
        bool jumped=false,ducked=false,second=false;
        float lip=track.Current.start;
        tap.Begin(18);
        double start=Time.realtimeSinceStartupAsDouble;
        int n=0,steps=0;
        while(n<450 && !r.Ended){
            double t=Time.realtimeSinceStartupAsDouble-start;
            while(steps*.008<t && !r.Ended){
                if(track.Index==0){
                    if(!jumped && r.Distance>=15.6f){r.QueueMove(false);jumped=true;}
                    if(!ducked && r.Distance>=lip+13.5f){r.QueueMove(true);ducked=true;}
                    if(!second && r.Distance>=lip+49.6f){r.QueueMove(false);second=true;}
                    r.AutoStep(r.Distance>=lip+32?1:0,true,.008f);
                }else pilot.Tick(r,true);
                steps++;
            }
            r.PreviewFrame(Time.deltaTime);
            if(t>=n/30.0){
                yield return end;
                frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,n.ToString("D4")+".jpg"),frame.EncodeToJPG(94));
                n++;
            }
            yield return null;
        }
        int count=tap.Save(System.IO.Path.Combine(dir,"sound.f32"));
        Debug.Log($"Preview frames={n} distance={r.Distance} samples={count} rate={AudioSettings.outputSampleRate} brushes={r.Brushes} shield={r.Rewards.Shield}");
        Destroy(frame);
        Application.Quit(!r.Ended && r.Brushes==0 && n==450 && count>0?0:1);
    }

    IEnumerator Endurance(TrainingRun r){
        r.Benchmarking=true;
        r.SetPreset(2);
        r.Restart();r.Track.Reset(2147);
        var pilot=new Driver();
        var times=new FrameTiming[1];
        var dt=new System.Collections.Generic.List<double>(76000);
        var process=System.Diagnostics.Process.GetCurrentProcess();
        for(int j=0;j<120;j++)yield return null;
        int steps=0,slow=0,gpuSamples=0,minute=0,collections=System.GC.CollectionCount(0);
        double cpu=0,gpu=0;
        double start=Time.realtimeSinceStartupAsDouble,prev=start;
        double cpuStart=process.TotalProcessorTime.TotalSeconds;
        int meshes=Resources.FindObjectsOfTypeAll<Mesh>().Length;
        while(prev-start<600 && !r.Ended){
            while(steps*.008<prev-start && !r.Ended){
                pilot.Tick(r,true);
                steps++;
            }
            r.PreviewFrame(Time.deltaTime);
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            double now=Time.realtimeSinceStartupAsDouble;
            double ms=(now-prev)*1000;
            dt.Add(ms);
            if(ms>16.667)slow++;
            if(FrameTimingManager.GetLatestTimings(1,times)>0 && times[0].gpuFrameTime>0){
                gpuSamples++;
                gpu+=times[0].gpuFrameTime;
                cpu+=times[0].cpuFrameTime;
            }
            if(now-start>=minute*60){
                process.Refresh();
                Debug.Log($"Soak second={now-start:F1} metres={r.Distance:F0} frames={dt.Count} wsMiB={process.WorkingSet64/1048576} privateMiB={process.PrivateMemorySize64/1048576} managedMiB={System.GC.GetTotalMemory(false)/1048576} collections={System.GC.CollectionCount(0)-collections} uploads={r.Scenery.Uploads}");
                minute++;
            }
            prev=now;
        }
        double cores=(process.TotalProcessorTime.TotalSeconds-cpuStart)/(prev-start);
        process.Dispose();
        dt.Sort();
        int n=dt.Count;
        int after=Resources.FindObjectsOfTypeAll<Mesh>().Length;
        Debug.Log($"Endurance {Screen.width}x{Screen.height} seconds={prev-start:F1} frames={n} fps={n/(prev-start):F2} p95ms={dt[(int)(n*.95)]:F2} p99ms={dt[(int)(n*.99)]:F2} maxms={dt[n-1]:F2} over16ms={slow} cpuCores={cores:F2} cpuFrameMs={cpu/Mathf.Max(1,gpuSamples):F2} gpuMs={gpu/Mathf.Max(1,gpuSamples):F2} gpuSamples={gpuSamples} meshes={meshes}/{after} distance={r.Distance:F1} brushes={r.Brushes}");
        Check(!r.Ended && r.Distance>13180 && r.Brushes==0 && after<=meshes+2,"ten minute live render");
        Application.Quit(failures==0?0:1);
    }

    IEnumerator Benchmark(TrainingRun r){
        // Use the same route and timestamps at all scales. Measure complete frames
        // including the HUD, uploads, physics, camera and Unity presentation.
        r.Benchmarking=true;
        bool valid=true;
        var durations=new System.Collections.Generic.List<double>(2000);
        foreach(int quality in new[]{2,1,0}){
            r.SetPreset(quality);
            r.Restart();r.Track.Reset(2147);
            var pilot=new Driver();
            durations.Clear();
            for(int i=0;i<64;i++)yield return null;
            yield return Picture("preset"+quality);
            for(int i=0;i<12;i++)yield return null;
            int before=r.Scenery.Uploads;
            double start=Time.realtimeSinceStartupAsDouble,prev=start;
            int steps=0,slow=0;
            while(prev-start<13 && !r.Ended){
                while(steps*.008<prev-start && !r.Ended){pilot.Tick(r,true);steps++;}
                r.PreviewFrame(Time.deltaTime);
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                double ms=(now-prev)*1000;
                durations.Add(ms);
                if(ms>16.667)slow++;
                prev=now;
            }
            durations.Sort();
            int n=durations.Count;
            var pipeline=UniversalRenderPipeline.asset;
            Debug.Log($"Benchmark {Screen.width}x{Screen.height} preset={quality} scale={pipeline.renderScale:F2} frames={n} duration={prev-start:F2} fps={n/(prev-start):F1} p95ms={durations[(int)(n*.95)]:F2} p99ms={durations[(int)(n*.99)]:F2} maxms={durations[n-1]:F2} over16ms={slow} distance={r.Distance:F1} uploads={r.Scenery.Uploads-before}");
            valid&=!r.Ended && r.Distance>275 && r.Brushes==0 && r.Scenery.Uploads>before;
        }
        Check(valid,"rendered traversal at every quality");
        Application.Quit(valid?0:1);
    }

    void CheckStreaming(TrainingRun r){
        foreach(int mode in new[]{0,1,2}){
            r.SetPreset(mode);
            r.Restart();r.Track.Reset(2147);
            var pilot=new Driver();
            var city=r.Scenery;
            int uploads=city.Uploads,maxLeaves=0,maxCars=0,coverage=0;
            bool valid=true;
            for(int i=0;i<5300 && !r.Ended;i++){
                pilot.Tick(r,true);
                if(i%24!=0)continue;
                int previous=city.Uploads;
                r.RenderTestPose();
                valid&=city.CheckDistricts(r.Distance%Yard.CityLoop,out int district);
                coverage|=1<<district;
                valid&=city.Uploads-previous<=1;
                maxLeaves=Mathf.Max(maxLeaves,city.LeafTriangles);
                maxCars=Mathf.Max(maxCars,city.DistantCars);
                valid&=city.DenseDistricts>=2 && city.DenseDistricts<=4 &&
                    city.DetailRows==3+mode && r.Track.DrawSections>=2 && r.Track.DrawSections<=3;
            }
            int loads=city.Uploads-uploads;
            Check(valid && r.Distance>Yard.CityLoop && !r.Ended && r.Brushes==0 &&
                maxCars>0 && maxLeaves<city.FullLeafTriangles/2 && coverage==0xfff && loads<=13,
                $"stream loop preset={mode} coverage={coverage:X3} uploads={loads} maxLeafTriangles={maxLeaves}/{city.FullLeafTriangles} distantCars={maxCars}");
        }
    }

    IEnumerator VerifyLobby(TrainingRun r){
        string dir=System.IO.Path.Combine(Application.temporaryCachePath,"stage6-"+System.Guid.NewGuid());
        System.IO.Directory.CreateDirectory(dir);
        string v1=System.IO.Path.Combine(dir,"runner-v1.json"),v2=System.IO.Path.Combine(dir,"runner-v2.json");
        string original="{\"version\":1,\"runs\":7,\"balance\":1417,\"bestScore\":19001,\"bestMetres\":3082}";
        System.IO.File.WriteAllText(v1,original);
        var saved=new ScoreBook(v2,v1);
        Check(saved.Record.balance==1417 && saved.Record.bestMetres==3082 && saved.Record.runs==7 &&
              saved.Record.bestScore==19001 && saved.Record.recent.Length==0,"legacy transfer");
        Check(saved.Equip(10) && saved.Equip(10) && saved.Record.balance==967 &&
              saved.Equip(15) && saved.Equip(7) && saved.Equip(1) && !saved.Equip(11) && saved.Record.balance==347,"one debit per item and funds check");
        var run=new RunRewards();
        for(int i=0;i<23;i++){
            saved.Begin();run.Reset();run.Collect(Prize.Coin);run.Advance(112,.1f);
            saved.Finish(run,112,i);saved.Finish(run,112,i);
        }
        var copy=new ScoreBook(v2,v1).Record;
        Check(copy.balance==370 && copy.runs==30 && copy.totalMetres==2576 && copy.recent.Length==20 &&
            copy.recent[0].seed==22 && copy.recent[19].seed==3 && copy.outfit[2]==10 && copy.outfit[3]==15 &&
            System.IO.File.ReadAllText(v1)==original,"outfit and 20 games reload without changing legacy file");
        System.IO.File.WriteAllText(v2,"{}");
        var recovered=new ScoreBook(v2,v1);
        Check(recovered.Record.runs==29 && recovered.Equip(8) && new ScoreBook(v2).Record.outfit[2]==8,"backup recovery");
        foreach(string path in new[]{v1,v2,v2+".bak"})System.IO.File.Delete(path);
        System.IO.Directory.Delete(dir);
        r.OpenTestHome();
        yield return new WaitForSeconds(.65f);
        Check(r.AtHome && r.Distance==0,"no movement before start");
        Check(r.TestMusic,"menu music loaded");
        Check(r.TestGlyphs,"Chinese menu font");
        yield return Picture("home");
        yield return Press(Key.DownArrow);
        yield return Press(Key.Enter);
        yield return Press(Key.DownArrow);
        yield return Press(Key.Enter);
        Check(r.TestBalance==500,"preview and confirm cost nothing");
        yield return Press(Key.Enter);
        yield return Press(Key.Enter);
        Check(r.TestBalance==400,"shop confirms one debit");
        yield return Press(Key.RightArrow);
        yield return Press(Key.DownArrow);
        yield return Press(Key.Enter);
        yield return Press(Key.Enter);
        yield return Press(Key.RightArrow);
        yield return Press(Key.DownArrow);
        yield return Picture("shop");
        yield return Press(Key.RightArrow);
        yield return Press(Key.DownArrow);
        yield return Picture("band");
        yield return Press(Key.Enter);
        yield return Press(Key.Escape);
        Check(r.TestBalance==280,"cancel purchase retains funds");
        yield return Press(Key.Escape);
        for(int i=0;i<3;i++)yield return Press(Key.DownArrow);
        yield return Press(Key.Enter);
        yield return Picture("options");
        yield return Press(Key.Tab);
        yield return Picture("audio");
        yield return Press(Key.RightArrow);
        yield return Press(Key.Tab);
        yield return Press(Key.Enter);
        yield return Press(Key.D);
        Check(r.TestKeys(Key.D,Key.A),"duplicate bindings swap");
        yield return Press(Key.Enter);
        yield return Press(Key.J);
        yield return Picture("controls");
        yield return Press(Key.Escape);
        yield return Press(Key.Enter);
        yield return Press(Key.J);
        yield return new WaitForSeconds(.26f);
        Check(r.Lane==-1 && r.Movement.Lens==72 && !r.AtHome,"rebound control and FOV");
        yield return Press(Key.Escape);
        yield return Press(Key.M);
        Check(r.AtHome && r.TestResults==1,"return from pause settles once");
        yield return Press(Key.Enter);
        while(!r.Ended && r.Distance<35)yield return null;
        Check(r.Ended && r.TestResults==2,"play from home and record result");
        int seed=r.Track.Seed;
        yield return Picture("results");
        yield return Press(Key.M);
        yield return Press(Key.DownArrow);
        yield return Press(Key.DownArrow);
        yield return Press(Key.Enter);
        yield return Picture("history");
        yield return Press(Key.Enter);
        Check(!r.AtHome && r.Track.Seed==seed && !r.Ended && r.TestResults==2,"history replays exact seed");
        Application.Quit(failures==0?0:1);
    }

    IEnumerator Start()
    {
        Application.runInBackground=true;
        // Keep the synthetic keyboard enabled when a windowed test loses focus.
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keyboard=InputSystem.AddDevice<Keyboard>();
        var r=GetComponent<TrainingRun>();
        var track=r.Track;
        yield return null;
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-endurance")>=0){
            yield return Endurance(r);
            yield break;
        }
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-verifyLobby")>=0){
            yield return VerifyLobby(r);
            yield break;
        }
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-strideClip")>=0){
            yield return Preview(r);
            yield break;
        }
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-qualityBench")>=0){
            yield return Benchmark(r);
            yield break;
        }
        int slots=0;
        var poolMeshes=new System.Collections.Generic.HashSet<Mesh>();
        foreach(var f in r.GetComponentsInChildren<MeshFilter>(true)){
            if(f.name!="Gate")continue;
            slots++;
            if(f.sharedMesh!=null)poolMeshes.Add(f.sharedMesh);
        }
        Check(slots==4*Route.GateCount && poolMeshes.Count<=3 && poolMeshes.Count>=2,
            $"gate slots={slots} variants={poolMeshes.Count}");
        VerifyRewards();
        VerifyMetro(r);
        Check(r.Sound.Ready,"loop formats and 3D audio");
        r.Restart();track.Reset(2147);
        yield return Press(Key.B);
        yield return new WaitForSeconds(.32f);
        var view=Camera.main;
        Check(!r.Bob && Mathf.Abs(view.transform.position.y-1.66f)<.0001f &&
              view.fieldOfView==71 && r.Movement.Footfalls>=1,"stable view retains cadence");
        var samples=new float[4096];
        // Unity allocates the output history on the first read.
        AudioListener.GetOutputData(samples,0);
        float quiet=r.Sound.WindLevel;
        yield return Press(Key.B);
        yield return Press(Key.T);
        yield return new WaitForSeconds(.52f);
        Check(r.Bob && view.fieldOfView>74 && r.Sound.WindLevel>quiet*2 && r.Sound.Running,"sprint optics and air speed");
        AudioListener.GetOutputData(samples,0);
        float peak=0;
        foreach(float sample in samples)peak=Mathf.Max(peak,Mathf.Abs(sample));
        Check(peak>.0001f && peak<1,"active listener peak="+peak);
        IEnumerator Opening(){
            while(!r.Ended && r.Distance<24-r.Speed*.43f)yield return null;
            yield return Press(Key.Space);
        }
        IEnumerator LowRoof(){
            while(!r.Ended && r.Distance<track.Current.start+22-r.Speed*.39f)yield return null;
            yield return Press(Key.S);
        }
        void SlideOnRoof(bool sprint,float dt){
            while(!r.Ended && r.Distance<track.Current.start+22-(sprint?8.6f:3.8f))r.AutoStep(0,sprint,dt);
            r.QueueMove(true);
        }
        void ClearFirst(bool fast,float dt){
            while(!r.Ended && r.Distance<(fast?13:19.5f))r.AutoStep(0,fast,dt);
            r.Jump();
            while(!r.Ended && r.Distance<30)r.AutoStep(0,fast,dt);
        }
        const int reportedSeed=1494309981;
        // Real keyboard path at the two input distances inferred from the crash log.
        foreach(float at in new[]{68.18f,70.9f}){
            r.Restart();track.Reset(reportedSeed);
            yield return Opening();
            if(Inspect && at<70){
                Check(r.HasEnvironment,"city reflection available");
                var pipeline=UniversalRenderPipeline.asset;
                var volume=VolumeManager.instance.stack;
                var occlusion=volume.GetComponent<ScreenSpaceAmbientOcclusionVolumeOverride>();
                var sun=FindAnyObjectByType<Light>();
                Check(occlusion!=null && occlusion.IsActive() && occlusion.afterOpaque &&
                    occlusion.depthSource==ScreenSpaceAmbientOcclusionDepthSource.Depth,"depth occlusion after opaque geometry");
                Check(sun.shadows==LightShadows.Soft && pipeline.shadowDistance>=80 &&
                    pipeline.shadowCascadeCount==4 && pipeline.mainLightShadowmapResolution>=4096,"four soft shadow cascades");
                Check(Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing && Camera.main.allowHDR &&
                    volume.GetComponent<Bloom>().IsActive() && volume.GetComponent<Tonemapping>().IsActive(),"HDR bloom and tonemapping");
                yield return Picture("rails");
            }
            int frame=Time.frameCount;
            double start=Time.realtimeSinceStartupAsDouble;
            Check(r.Rewards.Magnet>0 && r.Rewards.Coins>=3,"opening magnet and coins");
            yield return LowRoof();
            while(r.Distance<at && !r.Ended)yield return null;
            yield return Press(Key.RightArrow);
            while(r.Distance<at+4 && !r.Ended)yield return null;
            Check(!r.Ended && r.Lane==1 && r.Brushes==0 && r.Height>=Route.Roof-.001f,
                $"right arrow at {at:F2} distance={r.Distance:F2} y={r.Height:F3}");
            Check(r.Rewards.Double>0 && r.Rewards.Bonus>0,"first roof multiplier");
            if(Inspect && at>70)yield return Picture("roof");
            while(r.Distance<90 && !r.Ended)yield return null;
            double elapsedWall=Time.realtimeSinceStartupAsDouble-start;
            Debug.Log($"View sample {Screen.width}x{Screen.height} frames={Time.frameCount-frame} seconds={elapsedWall:F3} fps={(Time.frameCount-frame)/elapsedWall:F1}");
            Check(r.Rewards.Shield && r.Rewards.Coins>=25,"adjacent roof shield and magnet draw");
        }
        r.enabled=false;
        if(Inspect)yield return InspectMetro(r);
        CheckStreaming(r);
        r.Restart();track.Reset(reportedSeed);
        r.Rewards.Collect(Prize.Shield);
        while(r.Distance<42 && !r.Ended)r.AutoStep(1,false,.008f);
        if(track.Current.high)r.Jump();else r.BeginSlide();
        while(r.Distance<67.3f && !r.Ended)r.AutoStep(r.Lane,false,.008f);
        Check(!r.Ended && r.Rewards.Protection>2.9f && !r.Rewards.Shield && r.Lane==track.Current.safe,"escape train");
        while(r.Distance<102 && !r.Ended)r.AutoStep(r.Lane,false,.008f);
        Check(!r.Ended && r.Rewards.Protection==0,"safe after immunity");
        r.Restart();track.Reset(reportedSeed);
        r.Rewards.Collect(Prize.Shield);
        while(r.Distance<29 && !r.Ended)r.AutoStep(0,false,.008f);
        Check(!r.Ended && !r.Rewards.Shield && r.Rewards.Protection>2,"opening gate rescue");
        while(r.Distance<110 && !r.Ended)r.AutoStep(0,false,.008f);
        Check(r.Ended && Mathf.Abs(r.Distance-track.Current.start-22)<.2f,"missed roof slide fatal");
        r.Restart();
        Check(r.Rewards.Coins==0 && r.Rewards.Score==0 && !r.Rewards.Shield && r.Rewards.Magnet==0 && r.Rewards.Double==0,"clean restart");
        int leftSeed=1;
        while(Route.Generate(leftSeed,0,0).b!=-1)leftSeed++;
        int transfers=0,missed=0;
        foreach(int seedValue in new[]{reportedSeed,leftSeed})
        foreach(bool fast in new[]{false,true})
        foreach(float dt in new[]{.008f,.006f,.004f})
        foreach(bool jump in new[]{false,true})
        foreach(float offset in new[]{30f,30.25f,32f,35f,38f,39.75f}){
            r.Restart();track.Reset(seedValue);
            ClearFirst(fast,dt);
            SlideOnRoof(fast,dt);
            float lip=track.Current.start;
            int destination=track.Current.b;
            while(r.Distance<lip+offset&&!r.Ended)r.AutoStep(0,fast,dt);
            if(jump)r.Jump();
            while(r.Distance<lip+57.7f&&!r.Ended)r.AutoStep(destination,fast,dt);
            transfers++;
            if(r.Ended||r.Height<Route.Roof-.001f||r.Brushes!=0||r.Lane!=destination)missed++;
        }
        Check(missed==0,$"adjacent roofs failed {missed}/{transfers}");
        r.Restart();track.Reset(reportedSeed);
        while(r.Distance<42 && !r.Ended)r.AutoStep(1,false,.008f);
        if(track.Current.high)r.Jump();
        else r.BeginSlide();
        while(r.Distance<72&&!r.Ended)r.AutoStep(1,false,.008f);
        Check(r.Ended && r.Distance>67 && r.Distance<68,"ground train still blocks");
        r.Restart();track.Reset(reportedSeed);
        ClearFirst(false,.008f);
        SlideOnRoof(false,.008f);
        while(r.Distance<69&&!r.Ended)r.AutoStep(0,false,.008f);
        // About 0.11 s to leave the roof, then 0.54 s of free fall.
        for(int i=0;i<50;i++)r.AutoStep(-1,false,.008f);
        float falling=r.Height;
        for(int i=0;i<40;i++)r.AutoStep(-1,false,.008f);
        Check(!r.Ended && falling>2 && falling<2.4f && r.Height==0,
            $"empty lane y at 0.40s={falling:F2} at 0.72s={r.Height:F2}");
        r.Restart();track.Reset(reportedSeed);
        r.BeginSlide();
        for(int i=0;i<87;i++)r.AutoStep(0,false,.008f);
        r.QueueMove(false);
        for(int i=0;i<25;i++)r.AutoStep(0,false,.008f);
        Check(!r.Ended && r.Height>.5f,"buffer jump during slide recovery");
        Check(Route.Gate(true,Route.Roof,0,0)==Route.Hit.Clear &&
            Route.Gate(true,1.6f,0,0)==Route.Hit.Crash,"clear beam only from above");
        foreach(bool sprint in new[]{false,true}){
            r.Restart();track.Reset(reportedSeed);
            ClearFirst(sprint,.008f);
            SlideOnRoof(sprint,.008f);
            float lip=track.Current.start;
            int dest=track.Current.b;
            while(!r.Ended && r.Distance<lip+32)r.AutoStep(0,sprint,.008f);
            while(!r.Ended && r.Distance<lip+58-r.Speed*.38f)r.AutoStep(dest,sprint,.008f);
            r.QueueMove(false);
            while(!r.Ended && r.Distance<115)r.AutoStep(dest,sprint,.008f);
            Check(!r.Ended && r.Brushes==0 && r.Rewards.Shield && r.Rewards.Protection==0 &&
                r.Rewards.Double>0 && r.Height==0,$"two roof combo with landing sprint={sprint}");
        }
        // Traverse all six slalom rows at peak speed and check a missed closure.
        r.Restart();track.Reset(reportedSeed);
        var driver=new Driver();
        for(int n=0;n<2600 && track.Index<3 && !r.Ended;n++)driver.Tick(r,true);
        Check(track.Index==3 && !r.Ended && r.Brushes==0 && driver.shifts>=5 &&
            driver.slides>0 && driver.jumps>0 && r.Rewards.Protection==0,"peak speed mixed slalom");
        r.Restart();track.Reset(reportedSeed);
        driver=new Driver();
        while(!r.Ended && track.Index<2)driver.Tick(r,true);
        while(!r.Ended && track.Position<22)r.AutoStep(track.Current.b,true,.008f);
        Check(r.Ended && track.CrashReason.StartsWith("Closed track"),"red cross blocks straight run");
        int landings=0, bad=0;
        foreach(bool fast in new[]{false,true})
        foreach(float dt in new[]{.008f,.006f,.004f})
        for(int j=-4;j<=16;j++){
            r.Restart();track.Reset(166);
            ClearFirst(fast,dt);
            float lip=track.Current.start;
            while(r.Distance<lip+j && !r.Ended) r.AutoStep(0,fast,dt);
            r.Jump();
            while(r.Distance<lip+21.5f && !r.Ended && r.Brushes==0) r.AutoStep(r.Lane,fast,dt);
            landings++;
            if(r.Ended||r.Brushes!=0||r.Lane!=0||r.Height<3){
                if(bad<3) Debug.Log($"Ramp failure fast={fast} dt={dt} jump={j} offset={r.Distance-lip} lane={r.Lane} height={r.Height} ended={r.Ended}");
                bad++;
            }
        }
        Check(bad==0,$"ramp failed {bad}/{landings}");
        int straightFailures=0;
        for(int n=0;n<32;n++){
            r.Restart();track.Reset(166+n);
            ClearFirst(n%2==1,.008f);
            SlideOnRoof(n%2==1,.008f);
            while(r.Distance<107&&!r.Ended)r.AutoStep(r.Lane,n%2==1,.008f);
            if(r.Ended||r.Lane!=0||r.Brushes!=0||r.Height!=0)straightFailures++;
        }
        Check(straightFailures==0,$"straight ramp failed {straightFailures}/32");
        r.enabled=true;
        int blocks=0,forced=0,cues=0,quickTurns=0,tempos=0;
        int safe=0,fallback=0,gates=0,trains=0,lastTrain=0,maxGap=0,pairTrains=0;
        int[] counts=new int[22];
        float shortest=100;
        bool valid=true;
        for(int i=0;i<10000;i++){
            var p=Route.Generate(2147,i,safe);
            valid&=p.Valid(safe)&&p.Equals(Route.Generate(2147,i,safe));
            if(p.type==Route.Type.Express){
                trains++;pairTrains++;
                counts[(int)p.trainSpeed]++;
                maxGap=Mathf.Max(maxGap,i-lastTrain);
                lastTrain=i;
                shortest=Mathf.Min(shortest,p.WarningSeconds);
            }
            // Index zero is the opening. Only evaluate complete pairs (1,2), (3,4), ...
            if(i>0 && i%2==0){
                valid&=pairTrains==1;
                pairTrains=0;
            }
            int lanes=0;
            for(int j=0;j<Route.GateCount;j++){
                var h=Route.HazardAt(p,j);
                if(h.kind==Route.Obstacle.Open)continue;
                gates++;
                if(h.kind==Route.Obstacle.Block)blocks++;
                if(h.height==0)lanes|=1<<(h.lane+1);
                valid&=h.at>=14 && h.at<=112 && Mathf.Abs(h.lane)<=1;
                if(h.height>0)valid&=p.type==Route.Type.Roofs && h.at-p.start>=16;
                if(p.type==Route.Type.Express){
                    if(h.lane==p.a)valid&=h.at<p.WarningAt;
                    if(h.lane==p.b && p.extra)valid&=h.at<56||h.at>76;
                }
            }
            if(lanes==7)forced++;
            float previousAction=-100;
            if(p.type==Route.Type.Works)tempos|=1<<p.tempo;
            for(int row=0;row<Route.Rows;row++){
                int lane=Route.Guide(p,row);
                var step=Route.HazardAt(p,row*3+lane+1);
                valid&=step.kind!=Route.Obstacle.Block;
                if(row>0)valid&=Mathf.Abs(lane-Route.Guide(p,row-1))<=1;
                float z=Route.Beat(p,row);
                if(row>0 && z-Route.Beat(p,row-1)<19){
                    valid&=p.type==Route.Type.Works && z-Route.Beat(p,row-1)>=14;
                    quickTurns++;
                }
                if(step.kind!=Route.Obstacle.Open){
                    valid&=z-previousAction>=19;
                    previousAction=z;
                    cues++;
                }
            }
            if(p.type==Route.Type.Clear)fallback++;
            safe=p.safe;
        }
        Check(valid && fallback<100,"10000 joins fallback="+fallback);
        Check(tempos==15 && quickTurns>2000,$"slalom timing variations and recovery quickIntervals={quickTurns}");
        Check(gates>115000 && blocks>10000 && forced==10000 && cues>39000,
            $"gates={gates} closures={blocks} noIdleLane={forced} groundActions={cues}");
        Check(trains==4999+pairTrains && maxGap<=3 && shortest>=1.6f,
            $"trains={trains} gap={maxGap} min warning={shortest:F3}s");
        Check(counts[7]>0 && counts[12]>0 && counts[17]>0 && counts[21]>0,
            $"train speeds 7/12/17/21 counts={counts[7]}/{counts[12]}/{counts[17]}/{counts[21]}");
        // Move into a clear section after the final barrier on the train lane.
        // Check actual contact timing and a late dodge at both running speeds.
        r.enabled=false;
        foreach(int velocity in new[]{7,12,17,21}){
            int sample=1;
            while(sample<10000){
                var firstPlan=Route.Generate(sample,0,0);
                var next=Route.Generate(sample,1,firstPlan.safe);
                if(next.trainSpeed==velocity && Mathf.Abs(next.a-next.safe)==1)break;
                sample++;
            }
            foreach(bool sprint in new[]{false,true})
            foreach(bool dodge in new[]{false,true}){
                r.Restart();track.Reset(sample);
                var trainDriver=new Driver();
                while(track.Index==0&&!r.Ended)trainDriver.Tick(r,sprint);
                var plan=track.Current;
                float elapsed=0;
                while(!r.Ended && track.Index==1 && track.Position<110){
                    bool threatened=track.Position>=plan.WarningAt;
                    bool challenge=track.Position>=39 && (!dodge||elapsed<.63f);
                    trainDriver.Tick(r,sprint,challenge?plan.a:(int?)null);
                    if(threatened)elapsed+=.008f;
                }
                bool ok=dodge?!r.Ended && r.Brushes==0:
                    r.Ended && track.CrashReason.StartsWith("Oncoming") && elapsed>=1.6f &&
                    Mathf.Abs(track.Position+velocity*elapsed-115.15f)<.55f;
                Check(ok,$"train {velocity} sprint={sprint} dodge={dodge} seconds={elapsed:F2}");
            }
        }
        r.enabled=true;
        Check(TrainingRun.Cruise(0)==9.5f && TrainingRun.Cruise(1400)==16.5f && TrainingRun.Cruise(2500)==22,"speed");
        r.Restart();track.Reset(166);
        yield return new WaitForSeconds(.6f);
        yield return Press(Key.T);
        yield return Opening();
        yield return LowRoof();
        while(r.Distance<66&&!r.Ended) yield return null;
        int side=track.Current.b;
        yield return Press(Key.Space);
        yield return Press(side==1?Key.D:Key.A);
        while(r.Distance<89&&!r.Ended)yield return null;
        Check(r.Height>3 && !r.Ended,"roof");
        yield return Press(Key.Escape);
        float before=r.Distance;
        float beforeDouble=r.Rewards.Double;
        yield return new WaitForSeconds(.15f);
        Check(!r.Sound.Running,"paused wind");
        Check(r.Paused && r.Distance==before && beforeDouble>0 && r.Rewards.Double==beforeDouble,"pause and freeze timers");
        var qualityAsset=UniversalRenderPipeline.asset;
        if(Inspect){
            yield return new WaitForSeconds(.52f);
            yield return Picture("graphics");
        }
        yield return Press(Key.Digit1);
        Check(r.Preset==0 && qualityAsset.msaaSampleCount==1 && qualityAsset.renderScale<.8f &&
              r.Scenery.DetailRows==3 && r.Distance==before && r.Paused,"performance quality while paused");
        yield return Press(Key.RightArrow);
        Check(r.Preset==1 && qualityAsset.msaaSampleCount==2 && r.Distance==before && r.Paused,"balanced quality via arrow");
        yield return Press(Key.Digit3);
        Check(r.Preset==2 && qualityAsset.msaaSampleCount==4 && qualityAsset.renderScale==1 &&
              r.Distance==before && r.Paused && r.Rewards.Double==beforeDouble,"high quality restores native scale");
        yield return Press(Key.Escape);
        Check(r.Sound.Running,"wind resumes");
        r.Restart();track.Reset(2147);
        Check(r.Movement.Footfalls==0 && r.Movement.Landings==0 && r.Movement.Impact==0 && !r.Sound.Running,"reset movement and ambient loops");
        r.enabled=false;
        // Simulate the actual controller and collision code. Allow a reaction delay at every seam.
        var pilot=new Driver();
        int rescues=0;
        long baseline=0;
        for(int i=0;i<720000 && !r.Ended && r.Brushes==0;i++){
            pilot.Tick(r,i>=225000);
            if(r.Rewards.Protection>0)rescues++;
            if(i%2000==0){
                track.Place();
                if(i==20000)baseline=System.GC.GetTotalMemory(true);
                yield return null;
            }
            if(i==224999)Check(r.Distance>37000 && r.Speed==22,"1800 simulated seconds");
        }
        long delta=System.GC.GetTotalMemory(true)-baseline;
        Debug.Log($"Route stats joins={track.Index} distance={r.Distance} managed_delta={delta} brushes={r.Brushes}");
        Check(!r.Ended && r.Brushes==0 && track.Index>=1000 && rescues==0,"controller traversal without shield");
        Debug.Log($"Route density shifts={pilot.shifts} jumps={pilot.jumps} slides={pilot.slides} rescueFrames={rescues}");
        r.Restart();track.Reset(2147);
        int seed=track.Seed;
        var first=track.Current;
        // Drive directly into the opening gate.
        for(int n=0;n<4000 && !r.Ended;n++)r.AutoStep(track.Index==0?0:track.Current.a,true,.008f);
        r.RenderTestPose();
        Check(r.Ended && Camera.main.transform.position.z< -2 && !string.IsNullOrEmpty(track.CrashReason),"crash view");
        r.enabled=true;
        yield return new WaitForSeconds(1.3f);
        yield return Press(Key.F);
        Check(!r.Ended && track.Seed==seed && track.Current.Equals(first) && r.Speed<10,"replay");
        r.Restart();
        Check(track.Seed!=seed,"fresh seed");
        InputSystem.RemoveDevice(keyboard);
        Application.Quit(failures==0?0:1);
    }
}

