using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TrainingRun : MonoBehaviour
{
    const float Width=3.2f;
    public int Lane {get;private set;}
    public float Distance {get;private set;}
    public float Height {get;private set;}
    public float Slide {get;private set;}
    public bool Paused {get;private set;}
    public bool Fast {get;private set;}
    public bool Bob {get;private set;}=true;
    public static float Cruise(float metres)=>Mathf.Min(22,9.5f+metres*.005f);
    public float Speed => (Fast ? 22 : Cruise(Distance))*Mathf.Lerp(1,.52f,slow);
    Route route;
    internal readonly RunRewards Rewards=new();
    PickupLine line;
    ScoreBook book;
    float slow;
    float inputWindow;
    bool queuedSlide;
    bool grounded=true;
    public bool Ended {get;private set;}
    public int Brushes {get;private set;}
    string crashReason;
    public void Restart(bool replay=false){
        if(page!=Page.Play)LeaveLobby();
        route.Reset(replay?route.Seed:(int?)null);
        Rewards.Reset();
        line.Reset();
        book.Begin();
        Fast=false;
        Distance=Height=Slide=vertical=slideTime=slow=x=0;
        motion.Reset();
        foley.Stop();
        Lane=Brushes=0;
        inputWindow=0;
        grounded=true;Paused=Ended=false;
        Pose();
    }
    float vertical,slideTime,x;
    readonly Stride motion=new();
    RunAudio foley;
    internal RunAudio Sound=>foley;
    internal Stride Movement=>motion;
    internal bool Preview;
    bool Live=>!verify||enabled||Preview;
    internal void PreviewFrame(float dt){
        Pose();
        foley.Mix(route,motion,Speed,x,dt);
    }
    Camera view;
    Yard yard;
    CapsuleCollider body;
    GUIStyle label;
    bool verify, hideHud;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-verifyDisplay")>=0) return;
        new GameObject("Training run").AddComponent<TrainingRun>();
    }

    bool loading=true;
    Texture2D emblem;
    int bootStep;
    static readonly string[] bootText={"正在铺设轨道","正在调度列车","正在准备装备"};
    System.Collections.IEnumerator Start()
    {
        double started=Time.realtimeSinceStartupAsDouble;
        verify=Array.IndexOf(Environment.GetCommandLineArgs(),"-verifyRun")>=0;
        if(verify)Application.runInBackground=true;
        emblem=Resources.Load<Texture2D>("TransitMark");
        chinese=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},24);
        yield return null;
        if(verify && Array.IndexOf(Environment.GetCommandLineArgs(),"-verifyLobby")>=0){
            yield return new WaitForEndOfFrame();
            var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"..","metro-boot.png"),frame.EncodeToPNG());
            Destroy(frame);
            yield return null;
        }
        Application.targetFrameRate=120;
        view=Camera.main;
        view.nearClipPlane=.045f;
        var sun=FindAnyObjectByType<Light>();
        sun.transform.rotation=Quaternion.Euler(33,51,0);
        sun.shadows=LightShadows.Soft;
        sun.shadowStrength=.94f;
        sun.shadowBias=.15f;
        sun.shadowNormalBias=.35f;
        view.fieldOfView=71;
        view.farClipPlane=1050;
        view.clearFlags=CameraClearFlags.SolidColor;
        view.backgroundColor=new Color(.62f,.805f,.92f).gamma;
        view.allowHDR=true;
        var cameraData=view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing=true;
        cameraData.requiresDepthTexture=true;
        var volume=FindAnyObjectByType<UnityEngine.Rendering.Volume>();
        if(volume && volume.isGlobal){
            var profile=volume.profile;
            if(!profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments daylight))
                daylight=profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>();
            daylight.postExposure.Override(.34f);
            daylight.contrast.Override(5);
            daylight.saturation.Override(7);
        }
        body=new GameObject("Runner").AddComponent<CapsuleCollider>();
        body.radius=Route.FootRadius;
        yard=new Yard(transform,view.transform);
        bootStep=1;
        yield return null;
        course=new GameObject("Run content");
        course.transform.SetParent(transform,false);
        route=new Route(yard,course.transform);
        bootStep=2;
        yield return null;
        InitGraphics();
        book=verify?new ScoreBook(null):new ScoreBook(
            System.IO.Path.Combine(Application.persistentDataPath,"runner-v2.json"),
            System.IO.Path.Combine(Application.persistentDataPath,"runner-v1.json"));
        foley=new RunAudio(transform);
        line=new PickupLine(yard,course.transform,verify && Array.IndexOf(Environment.GetCommandLineArgs(),"-strideClip")<0);
        SetupLobby();
        yard.FinishLoading();
        Pose();
        if(!verify)Home();
        loading=false;
        if(verify)gameObject.AddComponent<RouteVerification>();
        Debug.Log($"Launch version={Application.version} bootMs={(Time.realtimeSinceStartupAsDouble-started)*1000:F0} graphics={SystemInfo.graphicsDeviceName}");
    }

    void OnApplicationQuit(){
        if(!verify && book!=null && page==Page.Play)book.Finish(Rewards,Distance,route.Seed);
    }

    void PauseRun(bool pause){
        Paused=pause;
        route.Pause(pause);
        line.Pause(pause);
        foley.Pause(pause);
    }
    void OnApplicationFocus(bool active)
    {
        if(!loading && !active && page==Page.Play && !verify && route!=null && !Ended)PauseRun(true);
    }

    void Update()
    {
        if(loading||Benchmarking)return;
        var k=Keyboard.current;
        if(page!=Page.Play){LobbyInput(k);return;}
        if(Ended){
            if(Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame){
                Vector2 pos=Pointer();
                pos.y+=(Screen.height/Mathf.Min(Screen.width/1280f,Screen.height/720f)-720)*.5f;
                for(int i=0;i<4;i++)if(ResultsArea(i,640,22).Contains(pos)){
                    if(i<2)Restart(i==1);
                    else if(i==2)Home();
                    else Application.Quit();
                    return;
                }
            }
            if(k!=null && (k.mKey.wasPressedThisFrame||k.escapeKey.wasPressedThisFrame)){Home();return;}
            if(k!=null && k.fKey.wasPressedThisFrame)Restart(true);
            else if(k!=null && (k.rKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame))Restart();
            else if(k!=null && k.qKey.wasPressedThisFrame)Application.Quit();
            return;
        }
        if(k!=null)
        {
            if(k.escapeKey.wasPressedThisFrame)PauseRun(!Paused);
            if(k.bKey.wasPressedThisFrame){Bob=!Bob;SaveOptions();}
            if(Paused && k.mKey.wasPressedThisFrame){Home();return;}
            if(k.hKey.wasPressedThisFrame) hideHud=!hideHud;
            if(k.f11Key.wasPressedThisFrame)ToggleWindow();
            if(Paused && k.qKey.wasPressedThisFrame) Application.Quit();
        }
        GraphicsInput(k);
        if(Paused||page!=Page.Play) return;
        if(k!=null)
        {
            if(k.tKey.wasPressedThisFrame) Fast=!Fast;
            int left=k[controls[0]].wasPressedThisFrame||k.leftArrowKey.wasPressedThisFrame?1:0;
            int right=k[controls[1]].wasPressedThisFrame||k.rightArrowKey.wasPressedThisFrame?1:0;
            Lane=Mathf.Clamp(Lane+right-left,-1,1);
            if(k[controls[2]].wasPressedThisFrame||k.upArrowKey.wasPressedThisFrame)QueueMove(false);
            else if(k[controls[3]].wasPressedThisFrame||k.downArrowKey.wasPressedThisFrame)QueueMove(true);
        }
        float dt=Mathf.Min(Time.deltaTime,.05f);
        while(dt>0 && !Ended){
            float step=Mathf.Min(dt,.008f);
            Step(step);dt-=step;
        }
        Pose();
        if(!Ended)foley.Mix(route,motion,Speed,x,Mathf.Min(Time.deltaTime,.05f));
    }

    // Allow a short early press during landing and slide recovery.
    internal void QueueMove(bool slide){
        queuedSlide=slide;
        inputWindow=.16f;
    }
    void Step(float dt){
        if(inputWindow>0 && grounded && slideTime<=0){
            if(queuedSlide)BeginSlide();else Jump();
            inputWindow=0;
        }
        inputWindow=Mathf.Max(0,inputWindow-dt);
        
        slow=Mathf.Max(0,slow-dt);
        bool onTop=Height>=Route.Roof-.001f;
        float oldSurface=route.Floor(x,onTop);
        route.Tick(Speed*dt,dt,!Live,x);
        Distance=route.Index*Route.Length+route.Position;
        float previousX=x;
        bool wasGrounded=grounded;
        x=Mathf.MoveTowards(x,Lane*Width,dt*15);
        slideTime=Mathf.Max(0,slideTime-dt);
        Slide=Mathf.MoveTowards(Slide,slideTime>.15f?1:0,dt*8);
        float floor=route.Floor(x,onTop);
        if(grounded && onTop && floor==0 && route.CanFinishStride(x,Lane))
            floor=Route.Roof;
        // The ramp can rise past the feet during a single step. Test against
        // its previous height as well, without climbing vertical train sides.
        float riseLimit=Speed*dt*Route.Roof/16+.0001f;
        bool above=Height>=oldSurface-.001f;
        bool followsRamp=above && floor-oldSurface<=riseLimit;
        if(floor>Height+.001f && !followsRamp)floor=0;
        Height+=vertical*dt-11*dt*dt;
        vertical-=22*dt;
        grounded=Height<=floor || (grounded && Height-floor<.045f);
        float descent=grounded&&!wasGrounded?-vertical:0;
        if(grounded){Height=floor;vertical=0;}
        int footfalls=motion.Footfalls;
        motion.Advance(dt,Speed,(x-previousX)/(15*dt),grounded,descent,vertical,Slide);
        if(Live && (motion.Touchdown>0 || motion.Footfalls!=footfalls))
            foley.Step(motion.Footfalls,floor>.01f,motion.Touchdown,motion.Effort);
        Rewards.Advance(Distance,dt);
        line.Tick(route,Rewards,x,Height,Slide);
        var hit=route.Check(x,Height,Slide,out int wall);
        bool wasProtected=Rewards.Protection>0;
        if(Rewards.Absorb(hit)){
            if(!wasProtected)line.ShieldBreak();
            // Clear solid train bodies immediately. A gate only spans one crossing.
            if(wall!=99 && hit==Route.Hit.Crash){
                Lane=route.Current.safe;
                x=Lane*Width;
                vertical=Height=Slide=slideTime=inputWindow=0;
                grounded=true;
            }
            return;
        }
        if(verify && hit!=Route.Hit.Clear)Debug.Log($"Contact {hit} z={Distance} x={x} y={Height} wall={wall}");
        if(hit==Route.Hit.Crash){
            crashReason=route.CrashReason;
            Debug.Log($"Run ended: {crashReason}, seed={route.Seed} distance={Distance:F2} x={x:F2} height={Height:F2} slide={Slide:F2}");
            Ended=true;route.Pause(true);foley.Stop();
            book.Finish(Rewards,Distance,route.Seed);
        }
        if(hit==Route.Hit.Brush){
            slow=1;Brushes++;
            if(wall!=99){
                int side=x>wall*Width?1:-1;
                Lane=Mathf.Clamp(wall+side,-1,1);x=Mathf.Clamp(wall*Width+side*1.66f,-Width,Width);
            }
        }
    }

    internal Route Track => route;
    internal bool HasEnvironment=>yard.HasEnvironment;
    internal void RenderTestPose()=>Pose();
    internal void Jump(){vertical=8.4f;grounded=false;}
    internal void BeginSlide(){
        slideTime=.78f;
        if(Live)foley.Slide();
    }
    internal void AutoStep(int lane,bool fast,float dt){
        Fast=fast; Lane=lane; Step(dt);
    }
    void Pose()
    {
        body.height=1.85f-Slide*.98f;
        body.center=Vector3.up*body.height*.5f;
        body.transform.position=new Vector3(x,Height,0);
        motion.CameraPose(view,new Vector3(x,1.66f+Height-Slide*.98f,Ended?-2.45f:0),Bob,slow);
        route.Place();
        line.Pose(route,Rewards,x,Height,Slide);
        yard.Pose((route.Index%(Yard.CityLoop/4)*Route.Length+route.Position)%Yard.CityLoop,motion);
    }

    static void Panel(Rect rect,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color=Color.white;
    }
    void Text(float px,float py,string str,int size,Color color)
    {
        label.fontSize=size;
        label.normal.textColor=color;
        GUI.Label(new Rect(px,py,900,48),str,label);
    }

    void OnGUI()
    {
        if(Event.current.type!=EventType.Repaint || (page==Page.Play && hideHud && !Paused && !Ended)) return;
        label??=new GUIStyle(GUI.skin.label) {font=chinese,fontStyle=FontStyle.Bold,wordWrap=false,richText=false};
        float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
        float w=Screen.width/scale,h=Screen.height/scale;
        Color ink=new Color(.025f,.075f,.115f,.92f),mint=new Color(.35f,1,.84f);
        if(loading){
            Panel(new Rect(0,0,w,h),new Color(.018f,.061f,.099f));
            float cx=w/2,cy=h/2;
            GUI.DrawTexture(new Rect(cx-78,cy-163,156,156),emblem);
            Words(cx-290,cy+7,"轨道疾行",38,Bright,580,TextAnchor.MiddleCenter);
            Words(cx-290,cy+70,"S U B W A Y     R U N",14,Accent,580,TextAnchor.MiddleCenter);
            Panel(new Rect(cx-120,cy+133,240,3),Card);
            Panel(new Rect(cx-120,cy+133,60+bootStep*78,3),Accent);
            Words(cx-290,cy+148,bootText[bootStep],15,Faint,580,TextAnchor.MiddleCenter);
            return;
        }
        if(page!=Page.Play){LobbyDraw(w,h);return;}
        if(Ended){
            Results(w,ink,mint);
            return;
        }
        string hint=slow>0?"发生擦碰    减速中":route.Hint(Lane,Speed,Height,grounded);
        if(hint!=null){
            Panel(new Rect(w/2-145,32,290,43),ink);
            Text(w/2-125,40,hint,18,new Color(1,.76f,.32f));
        }
        RewardHud(w,h,ink,mint);
        Panel(new Rect(w-202,26,174,77),ink);
        Text(w-182,35,Slide>0?"滑铲":!grounded?"腾空":Height>3?"车顶":"奔跑",15,mint);
        for(int i=-1;i<=1;i++)
            Panel(new Rect(w-179+(i+1)*44,68,36,8),Lane==i?mint:Color.gray);
        if(stats && !Paused){
            Panel(new Rect(w-202,111,174,36),ink);
            Text(w-191,118,frameText,14,mint);
        }
        if(Distance<115 && !Paused)
        {
            Panel(new Rect(w/2-320,h-65,640,40),ink);
            Text(w/2-301,h-56,$"{KeyLabel(0)} / {KeyLabel(1)}   换道      {KeyLabel(2)}   跳跃      {KeyLabel(3)}   滑铲      T   切换速度      ESC   暂停",15,Color.white);
        }
        if(Paused)GraphicsPanel(w,h,mint,ink);
    }
}



