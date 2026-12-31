using System;
using System.IO;
using UnityEngine;

internal enum Prize { Coin, Magnet, Double, Shield }

// Only advance from the runner's simulation steps. Wall-clock time includes pause.
internal sealed class RunRewards
{
    public int Score {get;private set;}
    public int Coins {get;private set;}
    public int Bonus {get;private set;}
    public float Magnet {get;private set;}
    public float Double {get;private set;}
    public float Protection {get;private set;}
    public bool Shield {get;private set;}
    public float Flash {get;private set;}
    public float Notice {get;private set;}
    public string Message {get;private set;}
    public float Clock {get;private set;}
    int metres;

    public void Reset(){
        Score=Coins=Bonus=metres=0;
        Magnet=Double=Protection=Flash=Notice=Clock=0;
        Shield=false; Message=null;
    }

    public void Advance(float distance,float dt){
        Clock=(Clock+dt)%360;
        Magnet=Mathf.Max(0,Magnet-dt);
        Double=Mathf.Max(0,Double-dt);
        Protection=Mathf.Max(0,Protection-dt);
        Flash=Mathf.Max(0,Flash-dt);
        Notice=Mathf.Max(0,Notice-dt);
        int whole=Mathf.FloorToInt(distance);
        Award(whole-metres);
        metres=whole;
    }

    void Award(int points){
        Score+=points;
        if(Double>0){Score+=points;Bonus+=points;}
    }

    public void Collect(Prize prize){
        if(prize==Prize.Coin){
            Coins++; Award(10); Flash=.20f;
            return;
        }
        Notice=1.35f;
        switch(prize){
            case Prize.Magnet: Magnet=15; Message="磁铁   +15 秒";break;
            case Prize.Double: Double=20; Message="双倍积分   +20 秒";break;
            case Prize.Shield: Shield=true; Message="护盾已就绪";break;
        }
    }

    public bool Absorb(Route.Hit hit){
        if(hit==Route.Hit.Clear)return false;
        if(Protection>0)return true;
        if(hit!=Route.Hit.Crash||!Shield)return false;
        Shield=false;Protection=3;Notice=1.3f;Message="护盾抵挡致命碰撞";
        return true;
    }
}

[Serializable]
internal struct ResultRow {
    public int score,metres,coins,seed;
    public string date;
}

[Serializable]
internal sealed class RunnerRecord {
    public int version,balance,bestScore,bestMetres,runs;
    public long totalMetres;
    public int owned;
    public int[] outfit;
    public ResultRow[] recent;
}

internal static class Gear {
    public static readonly string[] Names={
        "石墨黑","极光青","竞速橙","冰川白",
        "夜幕灰","海军蓝","松针绿","沙岩黄",
        "不佩戴","橙色脉冲","深海计时","银翼计时",
        "不佩戴","日光黄","薄荷绿","熔岩红"};
    public static readonly int[] Cost={0,100,180,300,0,120,200,320,0,300,450,600,0,80,140,200};
    public static readonly int[] Tint={0x282829,0x008e8a,0xd45219,0xd9e1e2,
        0x354044,0x1457a2,0x287055,0xca9d65,0,0xf38820,0x077ab3,0xc3cfd4,
        0,0xffc321,0x2fe2b3,0xdc3630};
}

internal sealed class ScoreBook {
    readonly string file;
    public RunnerRecord Record {get;private set;}
    public bool NewBest {get;private set;}
    public bool WriteFailed {get;private set;}
    bool settled,blocked,recovered;
    public ScoreBook(string path,string legacy=null){
        file=path;
        if(path!=null){
            bool prior=!File.Exists(path) && !File.Exists(path+".bak") && legacy!=null;
            string source=prior?legacy:path;
            foreach(string candidate in new[]{source,source+".bak"}){
                if(!File.Exists(candidate))continue;
                try{
                    var data=JsonUtility.FromJson<RunnerRecord>(File.ReadAllText(candidate));
                    if(data==null || data.version!=(prior?1:2) || data.balance<0 || data.bestScore<0 ||
                       data.bestMetres<0 || data.runs<0 || data.totalMetres<0)continue;
                    if(!prior && (data.outfit==null || data.outfit.Length!=4 || data.recent==null))continue;
                    if(prior){data.recent=Array.Empty<ResultRow>();data.outfit=null;data.owned=0;data.totalMetres=0;}
                    Record=data;
                    recovered=!prior && candidate!=source;
                    break;
                }catch(Exception e){Debug.LogWarning(e.Message);}
            }
            blocked=Record==null && (File.Exists(source)||File.Exists(source+".bak"));
            WriteFailed=blocked;
        }
        Record??=new RunnerRecord();
        Record.version=2;
        Record.recent??=Array.Empty<ResultRow>();
        if(Record.outfit==null || Record.outfit.Length!=4)Record.outfit=new int[]{0,4,8,12};
        Record.owned|=0x1111;
        for(int i=0;i<4;i++){
            int id=Record.outfit[i];
            if(id<4*i || id>=4*i+4 || !Has(id))Record.outfit[i]=i*4;
        }
    }
    public bool Has(int id)=>(Record.owned&(1<<id))!=0;
    public bool Equip(int id){
        if(blocked || id<0 || id>=Gear.Cost.Length)return false;
        int price=Has(id)?0:Gear.Cost[id];
        if(Record.balance<price)return false;
        int slot=id/4,old=Record.outfit[slot],bits=Record.owned;
        Record.balance-=price;
        Record.owned|=1<<id;
        Record.outfit[slot]=id;
        if(Save())return true;
        Record.balance+=price;
        Record.owned=bits;
        Record.outfit[slot]=old;
        return false;
    }
    public void Begin(){settled=NewBest=false;}
    public void Finish(RunRewards run,float distance,int seed=0){
        if(settled)return;
        settled=true;
        if(distance<1 && run.Coins==0)return;
        int metres=Mathf.FloorToInt(distance);
        Record.runs++;
        Record.balance+=run.Coins;
        NewBest=run.Score>Record.bestScore;
        Record.bestScore=Math.Max(Record.bestScore,run.Score);
        Record.bestMetres=Math.Max(Record.bestMetres,metres);
        Record.totalMetres+=metres;
        var rows=new ResultRow[Math.Min(20,Record.recent.Length+1)];
        Array.Copy(Record.recent,0,rows,1,rows.Length-1);
        rows[0]=new ResultRow{date=DateTime.Now.ToString("MM/dd  HH:mm"),seed=seed,coins=run.Coins,metres=metres,score=run.Score};
        Record.recent=rows;
        Save();
    }
    bool Save(){
        if(blocked)return false;
        if(file==null)return true;
        try{
            string temp=file+".tmp";
            File.WriteAllText(temp,JsonUtility.ToJson(Record,true));
            if(File.Exists(file))File.Replace(temp,file,recovered?null:file+".bak");
            else File.Move(temp,file);
            recovered=WriteFailed=false;
            return true;
        }catch(Exception e){
            WriteFailed=true;
            Debug.LogWarning("Score save failed: "+e.Message);
            return false;
        }
    }
}
