using UnityEngine;

public sealed partial class TrainingRun
{
    static readonly Color Night=new(.026f,.075f,.114f,.98f);
    static readonly Color Card=new(.082f,.159f,.204f,.96f);
    static readonly Color Accent=new(.31f,1f,.815f);
    static readonly Color Faint=new(.68f,.79f,.84f);
    static readonly Color Bright=Color.white;
    static Color Fade(float alpha)=>new(.009f,.043f,.071f,alpha);

    void Words(float x,float y,string text,int size,Color color,float width=900,TextAnchor anchor=TextAnchor.MiddleLeft){
        label.fontSize=size;label.normal.textColor=color;label.alignment=anchor;
        GUI.Label(new Rect(x,y,width,size*1.55f),text,label);
        label.alignment=TextAnchor.UpperLeft;
    }
    void Button(Rect area,int action,string text,bool selected=false,int size=19){
        buttons[buttonCount]=area;actions[buttonCount++]=action;
        var hover=area.Contains(Pointer());
        Panel(area,selected?Accent:hover?new Color(.16f,.33f,.39f):Card);
        if(hover)Panel(new Rect(area.x,area.yMax-3,area.width,3),Amber);
        Words(area.x+5,area.center.y-size*.775f,text,size,selected?Night:Bright,area.width-10,TextAnchor.MiddleCenter);
    }
    void LobbyDraw(float w,float h){
        buttonCount=0;
        var data=book.Record;
        if(page==Page.Home){
            // Soft lateral falloff preserves the train and the sunlit track.
            GUI.DrawTexture(new Rect(0,0,w,h),fadeStrip);
        }else if(page!=Page.Shop)Panel(new Rect(0,0,w,h),Fade(.8f));
        GUI.matrix*=Matrix4x4.Translate(new Vector3((w-1280)*.5f,(h-720)*.5f,0));
        GUI.DrawTexture(new Rect(65,44,50,50),emblem);
        Words(128,55,"SUBWAY   /   RUN",17,Accent);
        Panel(new Rect(1010,43,204,46),Night);
        Words(1030,51,"金币",17,Amber);
        Words(1090,49,$"{data.balance:N0}",21,Bright,102,TextAnchor.MiddleRight);
        if(page==Page.Home){
            Words(60,111,"轨道疾行",65,Bright);
            Words(67,218,"城市高架     /     第一人称无尽跑酷",18,Faint);
            for(int i=0;i<5;i++){
                int y=288+i*62;
                var rect=new Rect(68,y,338,52);
                Button(rect,i,homeItems[i],cursor==i,20);
                Words(87,y+15,"0"+(i+1),14,cursor==i?Night:Faint);
                if(cursor==i)Words(370,y+6,"›",24,Night);
            }
            Words(66,631,"最高分   "+data.bestScore.ToString("N0")+"       最远   "+data.bestMetres.ToString("N0")+" 米",17,Bright);
            Words(66,670,"方向键选择     Enter 确认     /     支持鼠标",14,Faint);
        }else{
            Button(new Rect(854,43,136,46),99,"Esc   返回",false,16);
            Words(62,100,page==Page.Shop?"外观商店":page==Page.History?"历史记录":"游戏设置",39,Bright);
            if(page==Page.Shop)ShopView(data);
            if(page==Page.Settings)OptionsView();
            if(page==Page.History)HistoryView(data);
        }
        if(book.WriteFailed || messageUntil>Time.unscaledTime){
            Panel(new Rect(437,30,411,47),Night);
            Words(439,40,book.WriteFailed?"存档写入失败，进度仅在本次运行有效":message,17,
                book.WriteFailed?Coral:Accent,407,TextAnchor.MiddleCenter);
        }
    }
    void ShopView(RunnerRecord data){
        for(int j=0;j<4;j++)Button(new Rect(68+j*125,190,119,44),80+j,categories[j],tab==j,17);
        for(int i=0;i<4;i++){
            int id=tab*4+i,y=254+i*68;
            bool current=i==cursor;
            Button(new Rect(68,y,494,59),i,"",current);
            Panel(new Rect(89,y+16,27,27),new Color((Gear.Tint[id]>>16)/255f,((Gear.Tint[id]>>8)&255)/255f,(Gear.Tint[id]&255)/255f));
            Words(132,y+13,Gear.Names[id],20,current?Night:Bright);
            Words(359,y+15,id==data.outfit[tab]?"已装备":book.Has(id)?"已拥有":Gear.Cost[id]+" 金币",17,
                current?Night:book.Has(id)?Faint:Amber,180,TextAnchor.MiddleRight);
        }
        int item=tab*4+cursor;
        string action=book.Has(item)?"装备":confirm==item?"确认支付 "+Gear.Cost[item]+" 金币并装备":"购买并装备";
        Button(new Rect(68,554,494,56),98,action+"     /     Enter",true);
        Words(67,636,"左右切换类别    上下试穿    外观不影响角色能力",16,Faint);
        Panel(new Rect(722,563,395,96),Night);
        Words(684,568,Gear.Names[item],26,Bright,470,TextAnchor.MiddleCenter);
        Words(684,615,"试穿预览    /    "+(tab==3?"右手":"左手"),16,Faint,470,TextAnchor.MiddleCenter);
    }
    void OptionsView(){
        Panel(new Rect(68,172,1146,444),Night);
        for(int i=0;i<3;i++)Button(new Rect(94+i*185,195,178,46),80+i,optionTabs[i],tab==i);
        for(int i=0;i<RowCount;i++){
            int y=264+i*65;
            Panel(new Rect(94,y,1094,55),cursor==i?Card:Fade(.5f));
            if(cursor==i)Panel(new Rect(94,y,4,55),Accent);
            Words(119,y+11,optionNames[tab][i],19,Bright);
            if(tab==2)Button(new Rect(820,y+4,334,47),i,OptionValue(i),binding&&cursor==i);
            else{
                Button(new Rect(820,y+5,56,45),10+i,"−",false,23);
                Button(new Rect(1098,y+5,56,45),i,"+",false,23);
                Words(881,y+13,OptionValue(i),18,Accent,212,TextAnchor.MiddleCenter);
            }
        }
        Words(68,652,tab==2?"Enter 修改    Esc 取消    重复按键自动交换    方向键始终可用":"Tab 切换类别    方向键选择及调整    自动保存",16,Faint);
    }
    void HistoryView(RunnerRecord data){
        string[] head={"历史最高分","最远距离","累计距离 · 6.0 起","累计局数"};
        string[] values={data.bestScore.ToString("N0"),data.bestMetres.ToString("N0")+" 米",data.totalMetres.ToString("N0")+" 米",data.runs.ToString("N0")};
        for(int i=0;i<4;i++){
            int x=68+i*289;
            Panel(new Rect(x,181,279,103),Night);
            Words(x+18,193,head[i],16,Faint);
            Words(x+17,225,values[i],26,i==0?Accent:Bright);
        }
        Words(68,304,"最近 20 局    /    选择记录可重跑同一路线",17,Faint);
        if(historyCount==0)Words(68,405,"完成一局后，这里会显示你的成绩。",22,Bright);
        for(int i=0;i<5 && tab*5+i<historyCount;i++){
            var entry=data.recent[tab*5+i];
            int y=349+i*53;
            Color color=cursor==i?Night:Bright;
            Button(new Rect(68,y,1146,47),i,"",cursor==i);
            Words(91,y+9,entry.date,17,color);
            Words(341,y+9,entry.score+" 分",17,color);
            Words(573,y+9,entry.metres+" 米",17,color);
            Words(792,y+9,"+"+entry.coins+" 金币",17,color);
            Words(1093,y+9,"重跑  ›",17,color);
        }
        if(TabCount>1){
            Button(new Rect(821,634,125,42),97,"上一页",false,16);
            Words(964,641,$"{tab+1} / {TabCount}",16,Bright);
            Button(new Rect(1088,634,125,42),96,"下一页",false,16);
        }
    }
}
