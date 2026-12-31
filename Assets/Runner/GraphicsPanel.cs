using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public sealed partial class TrainingRun
{
    const string PresetKey="SubwayRun.graphics.preset";
    static readonly string[] Modes={"性能","平衡","高画质"};
    static readonly string[] Choices={"1   性能","2   平衡","3   高画质"};
    static readonly float[] Scales={.78f,.90f,1f};
    static readonly int[] ShadowRange={42,62,84};
    static readonly int[] Range={140,175,210};
    internal int Preset {get;private set;}
    internal Yard Scenery=>yard;
    internal bool Benchmarking;
    bool stats;
    int frameCount;
    float elapsed;
    string frameText="正在测量";
    string detailText,shadowText;
    UniversalRenderPipelineAsset pipeline;
    int oldSamples,oldCascades,oldMap;
    float oldScale,oldDistance;

    void InitGraphics(){
        pipeline=UniversalRenderPipeline.asset;
        oldSamples=pipeline.msaaSampleCount;
        oldScale=pipeline.renderScale;
        oldCascades=pipeline.shadowCascadeCount;
        oldMap=pipeline.mainLightShadowmapResolution;
        oldDistance=pipeline.shadowDistance;
        SetPreset(verify?2:PlayerPrefs.GetInt(PresetKey,2),false);
    }
    void OnDestroy(){
        if(!pipeline)return;
        pipeline.msaaSampleCount=oldSamples;
        pipeline.renderScale=oldScale;
        pipeline.shadowCascadeCount=oldCascades;
        pipeline.mainLightShadowmapResolution=oldMap;
        pipeline.shadowDistance=oldDistance;
    }
    internal void SetPreset(int mode,bool save=false){
        Preset=mode=Mathf.Clamp(mode,0,2);
        pipeline.renderScale=Scales[mode];
        pipeline.msaaSampleCount=1<<mode;
        pipeline.shadowDistance=ShadowRange[mode];
        pipeline.shadowCascadeCount=mode==2?4:2;
        pipeline.mainLightShadowmapResolution=mode==2?4096:2048;
        yard.Quality=mode;
        route.DrawRange=Range[mode];
        detailText=$"{Mathf.RoundToInt(Scales[mode]*100)}%   渲染比例";
        shadowText=$"{ShadowRange[mode]} 米阴影";
        if(save && !verify){
            PlayerPrefs.SetInt(PresetKey,mode);
            PlayerPrefs.Save();
        }
        if(Paused)Pose();
    }

    void GraphicsInput(Keyboard keyboard){
        if(keyboard!=null && keyboard.f3Key.wasPressedThisFrame){stats=!stats;SaveOptions();}
        elapsed+=Time.unscaledDeltaTime;
        if(++frameCount>1 && elapsed>=.5f){
            if(stats || Paused)
                frameText=$"{Mathf.RoundToInt(frameCount/elapsed)} FPS    /    {1000*elapsed/frameCount:0.0} ms";
            elapsed=0;frameCount=0;
        }
        if(!Paused)return;
        int mode=Preset;
        if(keyboard!=null){
            if(keyboard.digit1Key.wasPressedThisFrame)mode=0;
            if(keyboard.digit2Key.wasPressedThisFrame)mode=1;
            if(keyboard.digit3Key.wasPressedThisFrame)mode=2;
            if(keyboard.leftArrowKey.wasPressedThisFrame)mode=(Preset+2)%3;
            if(keyboard.rightArrowKey.wasPressedThisFrame)mode=(Preset+1)%3;
        }
        var mouse=Mouse.current;
        if(mouse!=null && mouse.leftButton.wasPressedThisFrame){
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            Vector2 pos=mouse.position.ReadValue();
            pos=new Vector2((pos.x-Screen.width*.5f)/scale,(Screen.height*.5f-pos.y)/scale);
            for(int i=0;i<3;i++)if(Choice(i).Contains(pos))mode=i;
            if(new Rect(-244,47,226,38).Contains(pos)){Bob=!Bob;SaveOptions();}
            if(new Rect(39,47,204,38).Contains(pos)){stats=!stats;SaveOptions();}
            if(new Rect(-244,90,226,38).Contains(pos))ToggleWindow();
            if(new Rect(39,90,204,38).Contains(pos))Application.Quit();
            if(new Rect(-244,148,226,53).Contains(pos))PauseRun(false);
            if(new Rect(39,148,204,53).Contains(pos)){Home();return;}
        }
        if(mode!=Preset)SetPreset(mode,true);
    }
    static Rect Choice(int i)=>new Rect(-240+i*162,-68,156,44);

    void GraphicsPanel(float w,float h,Color mint,Color ink){
        float x=w*.5f,y=h*.5f;
        var muted=new Color(.72f,.80f,.86f);
        var slate=new Color(.11f,.2f,.26f);
        Panel(new Rect(0,0,w,h),new Color(.01f,.04f,.06f,.61f));
        Panel(new Rect(x-272,y-210,544,420),new Color(.025f,.072f,.104f,.98f));
        Panel(new Rect(x-272,y-210,544,4),mint);
        Text(x-242,y-185,"已暂停",31,Color.white);
        Text(x+77,y-173,frameText,16,mint);
        Text(x-240,y-112,"画质",14,mint);
        Text(x+80,y-112,$"{Screen.width}  x  {Screen.height}",15,muted);
        for(int i=0;i<3;i++){
            var rect=Choice(i);
            rect.position+=new Vector2(x,y);
            Panel(rect,i==Preset?mint:slate);
            Text(rect.x+16,rect.y+10,Choices[i],16,i==Preset?ink:Color.white);
        }
        Text(x-240,y-8,detailText,15,muted);
        Text(x-54,y-8,shadowText,15,muted);
        Text(x+117,y-8,Preset==0?"抗锯齿关闭":Preset==1?"2x MSAA":"4x MSAA",15,muted);
        Panel(new Rect(x-240,y+36,480,1),slate);
        Text(x-240,y+54,"B      镜头晃动   "+(Bob?"开":"关"),15,Color.white);
        Text(x+44,y+54,"F3     帧率显示   "+(stats?"开":"关"),15,Color.white);
        Text(x-240,y+96,"F11   全屏切换",15,Color.white);
        Text(x+44,y+96,"Q       退出游戏",15,Color.white);
        Panel(new Rect(x-240,y+142,480,1),slate);
        Text(x-240,y+159,"ESC    继续游戏",18,mint);
        Text(x+44,y+161,"M      结算并返回主菜单",15,muted);
    }
}
