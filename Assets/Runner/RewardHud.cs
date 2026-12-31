using UnityEngine;

public sealed partial class TrainingRun
{
    static readonly Color Amber=new(1,.79f,.27f);
    static readonly Color Ice=new(.38f,.81f,1);
    static readonly Color Coral=new(1,.46f,.5f);
    void RewardHud(float w,float h,Color ink,Color mint){
        var run=Rewards;
        Panel(new Rect(28,26,272,90),ink);
        Panel(new Rect(28,26,4,90),mint);
        Text(45,33,"分数",12,mint);
        Text(44,48,$"{run.Score:000000}",27,Color.white);
        Text(194,33,"金币",12,Amber);
        Text(193,48,$"{run.Coins:000}",27,Amber);
        Text(45,88,$"{Mathf.FloorToInt(Distance)} m     /     {Speed:0.0} m/s",15,Color.white);
        if(run.Flash>0 && !Paused){
            float t=1-run.Flash/.2f;
            Panel(new Rect(187,81,79*(1-t),2),Amber);
            for(int k=0;k<8;k++){
                float a=k*Mathf.PI*.25f;
                float r=10+33*t;
                Panel(new Rect(w*.5f+r*Mathf.Cos(a),h*.68f+r*Mathf.Sin(a)-t*23,4,4),
                    new Color(1,.82f,.27f,1-t));
            }
        }
        float y=127;
        void Meter(string title,Color color,float seconds,float duration){
            Panel(new Rect(28,y,183,33),ink);
            Panel(new Rect(28,y+30,183*(duration>0?seconds/duration:1),3),color);
            Text(39,y+5,title,14,color);
            Text(160,y+5,duration>0?$"{Mathf.CeilToInt(seconds)}s":"x1",14,Color.white);
            y+=39;
        }
        if(run.Protection>0){
            Meter("无敌保护",Ice,run.Protection,3);
            Panel(new Rect(0,0,w,5),Ice); Panel(new Rect(0,h-5,w,5),Ice);
        }
        if(run.Shield)Meter("护盾",Ice,0,0);
        if(run.Magnet>0)Meter("磁铁",Coral,run.Magnet,15);
        if(run.Double>0)Meter("双倍积分",mint,run.Double,20);
        if(run.Notice>0 && !Paused){
            Panel(new Rect(w-232,113,204,34),ink);
            Text(w-220,119,run.Message,15,Color.white);
        }
    }

    static readonly string[] ResultButtons={"R  新一局","F  重跑","M  主菜单","Q  退出"};
    static Rect ResultsArea(int i,float center,float top)=>new Rect(center-225+114*i,top+232,108,39);
    void Results(float w,Color ink,Color mint){
        var run=Rewards;
        var record=book.Record;
        float a=w/2-249,b=22;
        Panel(new Rect(a,b,498,286),ink);
        Panel(new Rect(a,b,498,4),book.NewBest?Amber:mint);
        Text(a+24,b+15,book.NewBest?"刷新纪录":"本局结束",21,book.NewBest?Amber:mint);
        Text(a+24,b+48,$"{run.Score:N0} 分",31,Color.white);
        Text(a+253,b+20,$"+{run.Coins} 金币",21,Amber);
        Text(a+253,b+54,$"余额   {record.balance:N0}",15,Color.white);
        Text(a+24,b+95,$"{Mathf.FloorToInt(Distance)} 米    /    擦碰 {Brushes} 次    /    双倍奖励 +{run.Bonus}",16,Color.white);
        Text(a+24,b+125,$"历史最佳    {record.bestScore:N0} 分    /    {record.bestMetres:N0} 米",16,mint);
        string why=crashReason switch{
            "Closed track   /   Change lane"=>"撞上封路围栏，请提前换道",
            "Overhead gate   /   Slide under"=>"撞上限高杆，请滑铲通过",
            "Low barrier   /   Jump over"=>"撞上矮栏，请跳跃通过",
            "Oncoming train   /   Change lane"=>"撞上迎面列车，请提前换道",
            _=>"撞上停靠列车，请换道或从斜坡上车"};
        Text(a+24,b+155,why,17,new Color(1,.69f,.37f));
        Text(a+24,b+184,book.WriteFailed?"保存失败，进度仅本次有效":$"路线编号   {route.Seed}",14,book.WriteFailed?Coral:Color.white);
        Panel(new Rect(a+24,b+218,450,1),new Color(.4f,.56f,.61f));
        for(int i=0;i<4;i++){
            var rect=ResultsArea(i,w/2,b);
            Panel(rect,i==0?mint:Card);
            Words(rect.x,rect.y+6,ResultButtons[i],16,i==0?Night:Bright,rect.width,TextAnchor.MiddleCenter);
        }
    }
}
