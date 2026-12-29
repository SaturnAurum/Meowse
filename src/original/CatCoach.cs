using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class DesktopCat
{
    CatPlan plan;
    ToolStripMenuItem coachMenu,boardLink,tryClaw;
    bool watchApps=true,remind=true,autoClaw=true;
    string coachFile,focusTitle;
    double nextPlanPoll,priorityUntil;
    DateTime agendaDate;

    void AddCoach(){
        string folder=Path.GetDirectoryName(config);
        coachFile=Path.Combine(folder,"coach.txt");
        plan=new CatPlan(test?null:Path.Combine(folder,"today.txt"));
        if(!test)try{
            if(File.Exists(coachFile)){
                string bits=File.ReadAllText(coachFile);
                if(Regex.IsMatch(bits,"^[01]{4}$")){
                    watchApps=bits[0]=='1';reactions.SiteHints=bits[1]=='1';
                    remind=bits[2]=='1';autoClaw=bits[3]=='1';
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        captionMenu.DropDownItems.Add(new ToolStripSeparator());
        var apps=new ToolStripMenuItem("按前台应用吐槽 · 本机处理"){Checked=watchApps,CheckOnClick=true};
        var sites=new ToolStripMenuItem("用浏览器标题区分网页类别"){Checked=reactions.SiteHints,Enabled=watchApps,CheckOnClick=true};
        apps.ToolTipText="只按应用类别和操作节奏挑台词，不截屏。";
        sites.ToolTipText="仅在本机临时匹配视频、购物、文档等常见站点，不保存标题。";
        apps.CheckedChanged+=delegate{
            watchApps=apps.Checked;sites.Enabled=watchApps;reactions.Reset();SaveCoach();
        };
        sites.CheckedChanged+=delegate{reactions.SiteHints=sites.Checked;SaveCoach();};
        captionMenu.DropDownItems.Add(apps);captionMenu.DropDownItems.Add(sites);
        coachMenu=new ToolStripMenuItem("猫咪监工");
        boardLink=new ToolStripMenuItem("今日计划");
        boardLink.Click+=delegate{BeginInvoke((Action)delegate{OpenChat(true);});};
        coachMenu.DropDownItems.Add(boardLink);
        var alarms=new ToolStripMenuItem("到点催办"){CheckOnClick=true,Checked=remind};
        var scratch=new ToolStripMenuItem("五分钟没回应就挠屏幕"){CheckOnClick=true,Checked=autoClaw,Enabled=remind};
        alarms.CheckedChanged+=delegate{
            remind=alarms.Checked;scratch.Enabled=remind;
            SaveCoach();RefreshPlan(DateTime.Now,"");nextPlanPoll=0;
        };
        scratch.CheckedChanged+=delegate{autoClaw=scratch.Checked;SaveCoach();};
        coachMenu.DropDownItems.Add(alarms);
        coachMenu.DropDownItems.Add(scratch);
        coachMenu.DropDownItems.Add(new ToolStripSeparator());
        tryClaw=new ToolStripMenuItem("现在挠一下");
        tryClaw.Click+=delegate{BeginInvoke((Action)delegate{ManualClaw();});};
        coachMenu.DropDownItems.Add(tryClaw);
        coachMenu.DropDownOpening+=delegate{
            boardLink.Text=plan.Menu(DateTime.Now);
            tryClaw.Enabled=!paused&&started;
        };
        menu.Items.Insert(2,coachMenu);
    }
    void SaveCoach(){
        if(test)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(coachFile));
            File.WriteAllText(coachFile,(watchApps?"1":"0")+(reactions.SiteHints?"1":"0")+
                (remind?"1":"0")+(autoClaw?"1":"0"));
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    string Quip(){
        reactions.Siamese=coat==6;
        return reactions.Now(remind?plan.Focus(DateTime.Now):null,watchApps);
    }
    void RefreshPlan(DateTime now,string status){
        agendaDate=now.Date;
        focusTitle=remind?plan.Focus(now):null;
        if(chat!=null&&chat.Planning)chat.SetCards(plan.Cards(now),now,status,remind);
    }
    void NoticeTask(string line){
        // Long lists belong in the chat. The desktop bubble is always short.
        int cut=line.IndexOf('\n');
        ShowCaption(cut>0?line.Substring(0,cut):line,false);
    }
    void ManualClaw(){
        if(shuttingDown||inRoom||paused||animal!=0)return;
        demo="scratch";
        ShowCaption("就挠一下。三道印子算一爪。",false);
    }
    void PollTasks(double time){
        nextPlanPoll=time+.8;
        DateTime now=DateTime.Now;
        if(agendaDate!=now.Date)RefreshPlan(now,"");
        if(!remind||time<priorityUntil||chatCaption&&time<captionUntil)return;
        bool claw;
        string line=plan.Poll(now,out claw,autoClaw);
        if(line==null)return;
        RefreshPlan(now,line);
        if(chat!=null&&chat.Visible&&!chat.Planning)chat.AddLine("cat",line);
        // This is an ordinary one-shot animation on the existing transparent
        // cat surface. No mouse filter, desktop capture, or synthetic input.
        demo=claw?"scratch":"meow";
        NoticeTask(line);
        priorityUntil=captionUntil=time+10;
        nextComment=captionUntil+(chatter==2?6:34);
    }
    bool RecordPlan(string text){
        DateTime now=DateTime.Now;
        int before=plan.Cards(now).Length;
        // This page only adds. Pasted lists may include their own heading.
        text=Regex.Replace(text,@"^(?:我的?)?(?:今日|今天)的?(?:计划|任务|待办|安排)(?:如下|是)?\s*[：:]?\s*","");
        string answer=plan.Add(text,now);
        RefreshPlan(now,answer);
        NoticeTask(answer);
        return plan.Cards(now).Length>before;
    }
    void ActOnTask(string command){
        DateTime now=DateTime.Now;
        string answer=plan.Handle(command,now);
        if(answer==null)return;
        RefreshPlan(now,answer);NoticeTask(answer);
    }
    bool LocalMessage(string message){
        DateTime now=DateTime.Now;
        string s=Regex.Replace(message,@"[\s，,！!。？?~～]+","").TrimEnd('喵','呀','吧','呢');
        string local;
        bool swipe=false;
        if(Regex.IsMatch(s,@"^(?:猫咪|小猫|喵喵)?(?:来|给我|帮我|快|现在|请)?(?:挠|抓)(?:我|一下|一爪|两下|裂)?(?:屏幕|桌面|抓板)?(?:一下|一爪|两下|给我看)?$")){
            swipe=!paused;
            local=swipe?"就挠一下。三道印子算一爪。":"我正在暂停跟随，先从托盘叫醒我。";
        }else if(Regex.IsMatch(s,@"^(?:猫咪|小猫|喵喵)?(?:来|给我|快|现在|请)?(?:吐槽(?:一下)?(?:我|一句|我一下|两句|我的操作)?|我(?:现在|刚才)?在(?:干嘛|干什么|干啥|做什么|忙什么)|现在喵一句)$")){
            local=Quip();
        }else{
            local=plan.Handle(message,now);
            if(local==null)return false;
            RefreshPlan(now,local);
            if(!remind)local+="\n到点催办已关，可在托盘的「猫咪监工」里开启。";
        }
        // These exchanges must never join the model's conversation history.
        chat.AddLine("user",message);chat.AddLine("cat",local);
        if(swipe)demo="scratch";
        if(chat.Visible&&chat.ContainsFocus)NoticeTask(local);
        return true;
    }
    void CheckCoach(){
        var now=new DateTime(2030,1,7,9,0,0);
        var sample=new CatPlan(null);
        string text=sample.Handle("今天下午三点提醒我交报告",now);
        bool claw;
        if(text==null||sample.Cards(now).Length!=1||sample.Cards(now)[0].Due!=now.AddHours(6)||
            sample.Poll(now.AddHours(6),out claw)==null||claw||
            sample.Poll(now.AddHours(6).AddMinutes(4),out claw)!=null||
            sample.Poll(now.AddHours(6).AddMinutes(5),out claw)==null||!claw)
            throw new InvalidDataException("Reminder timeline");
        sample.Handle("完成 1",now.AddHours(7));
        if(sample.Poll(now.AddHours(8),out claw)!=null || !sample.Cards(now)[0].Done ||
            sample.Cards(now.AddDays(1)).Length!=0 || sample.Handle("给我讲个笑话",now.AddDays(1))!=null)
            throw new InvalidDataException("Task clear / rollover / chat");
        var t=new DateTime(2030,1,7,10,0,0);
        foreach(string command in new[]{"开始 1","推迟 1 10分钟","完成 1","暂停 1",""}){
            var todo=new CatPlan(null);
            todo.Add("10:00 报告",t);
            todo.Poll(t,out claw);
            if(command.Length>0)todo.Handle(command,t.AddMinutes(1));
            string next=todo.Poll(t.AddMinutes(5),out claw,command.Length>0);
            if(claw || (command.Length>0)!=(next==null))
                throw new InvalidDataException("Unexpected claw after "+command);
        }
        using(chat=new CatChatWindow()){
            watchApps=false;
            if(!LocalMessage("今日计划：下午三点核对报告，晚上八点整理图纸")||
                !LocalMessage("完成 1")||!LocalMessage("吐槽我")||
                !LocalMessage("挠一下")||demo!="scratch"||LocalMessage("陪我说说话")||
                CatPrompt("好").Contains("核对报告")||plan.Cards(DateTime.Now).Length!=2)
                throw new InvalidDataException("Local-only chat commands");
            demo="";watchApps=true;
        }
        chat=null;
        Console.WriteLine("Local task / due / +5 min scratch / cancel / opt out / day rollover / local-only dispatch PASS");
    }
    async System.Threading.Tasks.Task CheckClaw(){
        // Full compiled renderer, virtual clock. No mouse or user desktop data.
        string path=Environment.GetEnvironmentVariable("PAWCURSOR_TEST_FRAMES");
        if(!String.IsNullOrEmpty(path))Directory.CreateDirectory(Path.Combine(path,"scratch"));
        int contacts=0;
        for(int i=0;i<83;i++){
            string cmd=String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "paintCat(470,365,1000,680,1,1.54,333,6,0,0,{0},{1},0,0,0,'{2}',1,0,0,1)",
                i==0?1:0,i*40,i==8?"scratch":"");
            var fields=(await view.ExecuteScriptAsync(cmd)).Trim('"').Split('|');
            if(fields.Length!=8||((i>=8&&i<73)!=(fields[2]=="scratch")))
                throw new InvalidDataException("Scratch state "+i);
            if(fields[3]!="0")contacts++;
            if(!String.IsNullOrEmpty(path))
                File.WriteAllBytes(Path.Combine(path,"scratch",i.ToString("D3")+".png"),Convert.FromBase64String(fields[7]));
        }
        if(contacts!=1||networkRequests!=0)throw new InvalidDataException("Scratch contact count");
        Console.WriteLine("Claw windup / single contact / fade / return PASS");
    }
}
