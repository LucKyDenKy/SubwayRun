using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TrainingRun
{
    const string Pref="SubwayRun.v2.";
    static readonly Key[] defaults={Key.A,Key.D,Key.Space,Key.S};
    readonly Key[] controls=(Key[])defaults.Clone();
    static readonly int[] caps={60,90,120,144,165,240};
    static readonly int[] widths={1280,1600,1920,2560,3840};
    static readonly string[][] optionNames={
        new[]{"画质","窗口分辨率","显示模式","帧率上限","帧率显示"},
        new[]{"基础视野","镜头晃动强度","菜单音乐","游戏音效"},
        new[]{"向左换道","向右换道","跳跃","滑铲","恢复默认键位"}
    };
    static readonly string[] optionTabs={"画面","视角与声音","操作"};
    int cap=2,shake=100,volume=100,musicLevel=48,resolution=2;
    bool fullscreen,binding;
    AudioSource theme;
    int Read(string name,int fallback,int max)=>verify?fallback:Mathf.Clamp(PlayerPrefs.GetInt(Pref+name,fallback),0,max);
    static bool Allowed(Key key)=>key==Key.Space || (key>=Key.A && key<=Key.Z &&
        key!=Key.B && key!=Key.H && key!=Key.M && key!=Key.T && key!=Key.Q && key!=Key.F && key!=Key.R);
    string KeyLabel(int action)=>controls[action]==Key.Space?"空格":controls[action].ToString();

    void LoadOptions(){
        cap=Read("cap",2,caps.Length-1);
        motion.Lens=Mathf.Clamp(Read("lens",71,95),60,95);
        shake=Read("shake",100,100);
        Bob=Read("bob",1,1)!=0;
        stats=Read("stats",0,1)!=0;
        volume=Read("volume",100,100);
        musicLevel=Read("music",48,100);
        fullscreen=Read("full",Screen.fullScreen?1:0,1)!=0;
        int current=System.Array.IndexOf(widths,Screen.width);
        resolution=Read("resolution",current<0?2:current,widths.Length-1);
        for(int i=0;i<4;i++){
            var key=(Key)Read("key"+i,(int)defaults[i],(int)Key.Z);
            if(!Allowed(key)||System.Array.IndexOf(controls,key,0,i)>=0){
                defaults.CopyTo(controls,0);
                break;
            }
            controls[i]=key;
        }
        if(!verify && PlayerPrefs.HasKey(Pref+"resolution"))ApplyScreen();
        ApplyOptions();
    }
    void ApplyOptions(){
        Application.targetFrameRate=caps[cap];
        motion.Strength=shake*.01f;
        theme.volume=musicLevel*.01f;
        foley.Gain=line.Gain=route.Gain=volume*.01f;
    }
    void SaveOptions(){
        ApplyOptions();
        if(verify)return;
        void Set(string key,int value)=>PlayerPrefs.SetInt(Pref+key,value);
        Set("cap",cap);Set("lens",(int)motion.Lens);Set("shake",shake);
        Set("bob",Bob?1:0);Set("stats",stats?1:0);Set("volume",volume);Set("music",musicLevel);
        for(int i=0;i<4;i++)Set("key"+i,(int)controls[i]);
        PlayerPrefs.Save();
    }
    void ApplyScreen(){
        if(verify)return;
        int width=widths[resolution];
        Screen.SetResolution(width,width*9/16,fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
        PlayerPrefs.SetInt(Pref+"full",fullscreen?1:0);
        PlayerPrefs.SetInt(Pref+"resolution",resolution);
        PlayerPrefs.Save();
    }
    void ToggleWindow(){fullscreen=!fullscreen;ApplyScreen();}
    string OptionValue(int i){
        if(tab==0)return i switch{
            0=>Modes[Preset],1=>$"{widths[resolution]} × {widths[resolution]*9/16}",
            2=>fullscreen?"无边框全屏":"窗口",3=>caps[cap]+" FPS",_=>stats?"开":"关"};
        if(tab==1)return i switch{
            0=>motion.Lens+"°",1=>Bob?shake+"%":"关",2=>musicLevel+"%",_=>volume+"%"};
        return i==4?"重置":binding && cursor==i?"请按键":KeyLabel(i);
    }
    void ChangeOption(int delta){
        if(tab==0){
            if(cursor==0)SetPreset((Preset+delta+3)%3,true);
            if(cursor==1){
                int max=widths.Length-1;
                while(max>0 && widths[max]>Display.main.systemWidth)max--;
                resolution=(resolution+delta+max+1)%(max+1);
                ApplyScreen();
            }
            if(cursor==2)ToggleWindow();
            if(cursor==3)cap=(cap+delta+caps.Length)%caps.Length;
            if(cursor==4)stats=!stats;
        }else if(tab==1){
            if(cursor==0)motion.Lens=Mathf.Clamp(motion.Lens+delta,60,95);
            if(cursor==1){
                shake=Mathf.Clamp((Bob?shake:0)+delta*10,0,100);
                Bob=shake>0;
                if(!Bob)shake=100;
            }
            if(cursor==2)musicLevel=Mathf.Clamp(musicLevel+delta*4,0,100);
            if(cursor==3)volume=Mathf.Clamp(volume+delta*5,0,100);
        }else if(cursor==4)defaults.CopyTo(controls,0);
        else {binding=true;return;}
        SaveOptions();
    }
    void CaptureKey(Keyboard keyboard){
        foreach(var button in keyboard.allKeys){
            if(!button.wasPressedThisFrame)continue;
            var key=button.keyCode;
            if(key==Key.Escape){binding=false;return;}
            if(!Allowed(key)){Toast("请用空格或未保留的英文字母");return;}
            int other=System.Array.IndexOf(controls,key);
            if(other>=0)controls[other]=controls[cursor];
            controls[cursor]=key;
            binding=false;
            SaveOptions();
            Toast("按键已保存");
            return;
        }
    }
}
