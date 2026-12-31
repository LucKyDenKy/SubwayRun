using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TrainingRun
{
    enum Page {Play,Home,Shop,History,Settings}
    Page page;
    GameObject course;
    Transform displayTrain;
    Font chinese;
    Texture2D fadeStrip;
    Color sky;
    int mask,tab,cursor;
    int confirm=-1;
    float messageUntil;
    string message;
    static readonly string[] homeItems={"开始游戏","外观商店","历史记录","游戏设置","退出游戏"};
    static readonly string[] categories={"手套","衣袖","运动手表","腕带"};
    readonly Rect[] buttons=new Rect[40];
    readonly int[] actions=new int[40];
    int buttonCount;
    int historyCount=>book.Record.recent.Length;
    int RowCount=>page switch{
        Page.Shop=>4, Page.History=>Mathf.Clamp(historyCount-tab*5,1,5),
        Page.Settings=>optionNames[tab].Length,_=>5};
    int TabCount=>page switch{
        Page.Shop=>4,Page.Settings=>3,Page.History=>Mathf.Max(1,(historyCount+4)/5),_=>1};

    void SetupLobby(){
        fadeStrip=new Texture2D(512,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        for(int j=0;j<512;j++)fadeStrip.SetPixel(j,0,Fade(.95f*(1-Mathf.SmoothStep(0,1,(j/511f-.18f)/.52f))));
        fadeStrip.Apply(false,true);
        sky=view.backgroundColor;
        mask=view.cullingMask;
        theme=gameObject.AddComponent<AudioSource>();
        theme.playOnAwake=false;
        theme.loop=true;
        theme.clip=Resources.Load<AudioClip>("Terminus");
        LoadOptions();
        yard.Dress(book.Record.outfit);
    }
    internal bool TestKeys(Key a,Key b)=>controls[0]==a && controls[1]==b;
    internal bool TestMusic=>theme.isPlaying && theme.clip.length>23;
    internal bool TestGlyphs=>chinese && chinese.HasCharacter('轨') && chinese.HasCharacter('币');
    internal int TestBalance=>book.Record.balance;
    internal int TestResults=>book.Record.runs;
    internal bool AtHome=>page==Page.Home;
    internal void OpenTestHome(){
        if(!verify)return;
        Restart();
        book=new ScoreBook(null);
        book.Record.balance=500;
        Home();
    }
    void Home(){
        if(page==Page.Play && !Ended)book.Finish(Rewards,Distance,route.Seed);
        Paused=Ended=false;
        route.Pause(true);
        foley.Stop();line.Reset();
        course.SetActive(false);
        if(!displayTrain)displayTrain=yard.Car(transform,31,true);
        displayTrain.localPosition=new Vector3(0,0,6.8f);
        displayTrain.gameObject.SetActive(true);
        if(!theme.isPlaying)theme.Play();
        ChangePage(Page.Home);
    }
    void ChangePage(Page next){
        page=next;
        cursor=tab=buttonCount=0;
        binding=false;confirm=-1;messageUntil=0;
        view.backgroundColor=page==Page.Shop?new Color(.10f,.22f,.26f):sky;
        view.cullingMask=page==Page.Shop?1<<29:mask;
        yard.ShowHands(false);
        if(page==Page.Shop){cursor=book.Record.outfit[0];TryOn();}
        else yard.Dress(book.Record.outfit);
        LobbyPose();
    }
    void LeaveLobby(){
        page=Page.Play;
        theme.Stop();
        displayTrain.gameObject.SetActive(false);
        course.SetActive(true);
        view.backgroundColor=sky;
        view.cullingMask=mask;
        yard.Dress(book.Record.outfit);
        yard.ShowHands(true);
        buttonCount=0;
    }
    void LobbyPose(){
        float t=Time.unscaledTime;
        if(page==Page.Shop){
            view.fieldOfView=46;
            view.transform.rotation=Quaternion.identity;
            yard.InspectHand(tab==3,4+11*Mathf.Sin(t*.82f));
        }else{
            view.fieldOfView=47;
            view.transform.SetPositionAndRotation(new Vector3(-4.16f,1.48f,1.6f+.22f*Mathf.Sin(t*.33f)),
                Quaternion.Euler(-2.3f,16,0));
            yard.Pose(38,motion);
        }
    }
    void TryOn(){
        var outfit=(int[])book.Record.outfit.Clone();
        outfit[tab]=tab*4+cursor;
        yard.Dress(outfit);
    }
    void Toast(string text){message=text;messageUntil=Time.unscaledTime+2;}
    void SelectRow(int row){
        confirm=-1;cursor=row;messageUntil=0;
        if(page==Page.Shop)TryOn();
    }
    void SelectTab(int next){
        tab=(next+TabCount)%TabCount;
        SelectRow(page==Page.Shop?book.Record.outfit[tab]%4:0);
    }
    void Activate(int delta=1){
        if(page==Page.Home){
            switch(cursor){
                case 0:Restart();break;
                case 1:ChangePage(Page.Shop);break;
                case 2:ChangePage(Page.History);break;
                case 3:ChangePage(Page.Settings);break;
                case 4:Application.Quit();break;
            }
        }else if(page==Page.Shop){
            int id=tab*4+cursor;
            if(!book.Has(id)){
                if(book.Record.balance<Gear.Cost[id]){Toast("金币不足，继续跑酷收集金币");return;}
                if(confirm!=id){confirm=id;return;}
            }
            confirm=-1;
            Toast(book.Equip(id)?"已装备  "+Gear.Names[id]:"未能保存，未扣除金币");
        }else if(page==Page.History && historyCount>0){
            int seed=book.Record.recent[tab*5+cursor].seed;
            Restart();
            route.Reset(seed);
            Pose();
        }else if(page==Page.Settings)ChangeOption(delta);
    }
    void Back(){
        if(confirm>=0){confirm=-1;return;}
        if(page!=Page.Home)ChangePage(Page.Home);
    }
    Vector2 Pointer(){
        if(Mouse.current==null)return new Vector2(-1,-1);
        var pos=Mouse.current.position.ReadValue();
        float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        return new Vector2(640+(pos.x-Screen.width*.5f)/scale,360+(Screen.height*.5f-pos.y)/scale);
    }
    void Click(int action){
        if(action==99){Back();return;}
        if(action==98){Activate();return;}
        if(action==97){SelectTab(tab-1);return;}
        if(action==96){SelectTab(tab+1);return;}
        if(action>=80){SelectTab(action-80);return;}
        int row=action%10;
        if(row>=RowCount)return;
        if(cursor!=row)SelectRow(row);
        if(page!=Page.Shop)Activate(action>=10?-1:1);
    }
    void LobbyInput(Keyboard k){
        LobbyPose();
        if(binding){if(k!=null)CaptureKey(k);return;}
        if(Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame){
            var p=Pointer();
            for(int j=buttonCount-1;j>=0;j--)if(buttons[j].Contains(p)){Click(actions[j]);return;}
        }
        if(k==null)return;
        if(k.escapeKey.wasPressedThisFrame){Back();return;}
        if(k.upArrowKey.wasPressedThisFrame)SelectRow((cursor+RowCount-1)%RowCount);
        if(k.downArrowKey.wasPressedThisFrame)SelectRow((cursor+1)%RowCount);
        if(k.tabKey.wasPressedThisFrame)SelectTab(tab+1);
        int dx=(k.rightArrowKey.wasPressedThisFrame?1:0)-(k.leftArrowKey.wasPressedThisFrame?1:0);
        if(dx!=0){
            if(page==Page.Settings && tab!=2)ChangeOption(dx);
            else SelectTab(tab+dx);
        }
        if(k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)Activate();
    }
}
