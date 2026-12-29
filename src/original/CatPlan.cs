using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Daily planner. A null path is an in-memory instance. All operations are on
// the desktop UI thread and take the same local wall clock, including tests.
internal sealed class CatPlan
{
    public sealed class Card {
        public string Title,Status;
        public DateTime Due;
        public bool Done,Started;
    }
    enum Mode { Pending, Later, Working, Paused, Done }
    sealed class Job {
        public string Title;
        public DateTime Due,Next;
        public Mode State;
        public int Notices;
        public bool Open { get { return State!=Mode.Done && State!=Mode.Paused; } }
        public string Status {
            get {
                if(State==Mode.Done)return "已完成";
                if(State==Mode.Paused)return "已暂停";
                if(State==Mode.Working)return "专注中";
                if(Notices>1)return "已催过";
                if(Notices>0)return "已提醒";
                return State==Mode.Later?"已推迟":"待办";
            }
        }
    }
    const int MaxCount=24, MaxTitle=96;
    const string TodayOnly="我只看守今天的计划。请给我今天的时间，没改动清单喵。";
    const string Help="试试「今日计划 14:30 写报告，16点开会」或「10分钟后提醒我喝水」。发「今日计划」查看，发「开始 1」「完成 1」「推迟 1 10分钟」安排进度。";
    const string Check="没记上。写清今天的时间和要办的事，比如「下午三点提醒我交报告」。";
    readonly string path;
    readonly List<Job> jobs=new List<Job>();
    DateTime day,canNotify,canClaw,confirmBefore;
    Job last;
    bool initialized,unreadable;

    public CatPlan(string path){this.path=path;}

    static string Time(DateTime t){return t.ToString("HH:mm",CultureInfo.InvariantCulture);}
    static string Short(string s){
        var value=new StringInfo(s);
        return value.LengthInTextElements<=16?s:value.SubstringByTextElements(0,16)+"…";
    }
    static string Tag(Job j){return "「"+Short(j.Title)+"」";}
    static DateTime Stamp(long ticks){return new DateTime(ticks,DateTimeKind.Local);}
    static long Read(string s){return Int64.Parse(s,CultureInfo.InvariantCulture);}

    // One replaceable, versioned UTF-8 file. Titles are single-line text.
    // A malformed or inaccessible file is never overwritten with an empty list.
    void Ensure(DateTime now){
        if(initialized && day==now.Date)return;
        bool initial=!initialized;
        initialized=true;
        day=now.Date; jobs.Clear();last=null;
        canNotify=canClaw=confirmBefore=DateTime.MinValue;
        if(path==null)return;
        if(!initial){Save();return;}
        try{
            if(!File.Exists(path))return;
            if(new FileInfo(path).Length>65536)throw new InvalidDataException();
            string[] rows=File.ReadAllLines(path,Encoding.UTF8);
            if(rows.Length<1 || rows.Length>MaxCount+1)throw new InvalidDataException();
            string[] h=rows[0].Split('\t');
            if(h.Length!=5||h[0]!="PawPlan1")throw new InvalidDataException();
            if(Stamp(Read(h[1]))!=day){Save();return;}
            canNotify=Stamp(Read(h[2]));canClaw=Stamp(Read(h[3]));
            for(int i=1;i<rows.Length;i++){
                string[] r=rows[i].Split('\t');
                if(r.Length!=5||r[4].Length==0||r[4].Length>MaxTitle)throw new InvalidDataException();
                var j=new Job{Due=Stamp(Read(r[0])),Next=Stamp(Read(r[1])),State=(Mode)checked((int)Read(r[2])),
                    Notices=checked((int)Read(r[3])),Title=r[4]};
                if(!Enum.IsDefined(typeof(Mode),j.State)||j.Notices<0||j.Notices>3||j.Due.Date!=day)
                    throw new InvalidDataException();
                jobs.Add(j);
            }
            int current=checked((int)Read(h[4]));
            if(current>=0 && current<jobs.Count)last=jobs[current];
        }catch(Exception ex){
            if(!(ex is IOException || ex is UnauthorizedAccessException || ex is FormatException ||
                 ex is OverflowException || ex is ArgumentException || ex is InvalidDataException))throw;
            unreadable=true;jobs.Clear();canNotify=canClaw=DateTime.MinValue;
        }
    }
    string Save(){
        if(path==null)return "";
        const string warning="\n计划暂时只能留在内存里，重启后可能丢失。";
        if(unreadable)return warning;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var lines=new List<string>();
            lines.Add(String.Join("\t","PawPlan1",day.Ticks,canNotify.Ticks,canClaw.Ticks,jobs.IndexOf(last)));
            foreach(var j in jobs)
                lines.Add(String.Join("\t",j.Due.Ticks,j.Next.Ticks,(int)j.State,j.Notices,j.Title));
            string tmp=path+".new";
            File.WriteAllLines(tmp,lines,new UTF8Encoding(false));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            return "";
        }catch(IOException){return warning;}catch(UnauthorizedAccessException){return warning;}
    }
    public Card[] Cards(DateTime now){
        Ensure(now);
        return jobs.Select(j=>new Card{Title=j.Title,Due=j.Due,Status=j.Status,
            Done=j.State==Mode.Done,Started=j.State==Mode.Working}).ToArray();
    }
    public string Menu(DateTime now){
        Ensure(now);
        return "今日计划 · "+jobs.Count(j=>j.State==Mode.Done)+"/"+jobs.Count+" 已完成";
    }
    Job Current(){
        return jobs.FirstOrDefault(j=>j.State==Mode.Working)
            ?? jobs.Where(j=>j.Open).OrderBy(j=>j.Due).FirstOrDefault();
    }
    public string Focus(DateTime now){
        Ensure(now);
        Job j=Current();
        return j==null?null:Short(j.Title);
    }
    string Line(Job j){
        return (jobs.IndexOf(j)+1)+". "+Time(j.Due)+"  "+j.Title+" · "+j.Status;
    }
    string List(DateTime now){
        if(jobs.Count==0)return (unreadable?"本地清单暂时读不到。":"今天还没给我派活儿。")+"\n"+Help;
        return Menu(now)+"\n"+String.Join("\n",jobs.Select(Line));
    }

    public string Poll(DateTime now,out bool scratch,bool claws=true){
        Ensure(now);scratch=false;
        if(now<canNotify || jobs.Count==0)return null;
        Job j=null;
        foreach(Job item in jobs){
            if(!item.Open || item.Notices>=3 || item.Next>now)continue;
            if(item.Notices==1 && now<canClaw)continue;
            if(j==null || item.Next<j.Next)j=item;
        }
        if(j==null)return null;
        last=j;
        int index=jobs.IndexOf(j)+1;
        string words;
        if(j.State==Mode.Working){
            j.Notices=3;
            words="专注了 25 分钟，"+Tag(j)+"进展如何？做好了回「完成 "+index+"」，我给你踩个章。";
        }else if(j.Notices==0){
            j.Notices=1;j.Next=now.AddMinutes(5);
            words=Time(j.Due)+" 的"+Tag(j)+"到点啦。回「开始 "+index+"」，"+(claws?"五分钟没动静我就磨爪喵。":"五分钟后我再来问你。");
        }else if(j.Notices==1){
            j.Notices=2;j.Next=now.AddMinutes(25);
            scratch=claws;if(claws)canClaw=now.AddMinutes(3);
            words=(!claws?"五分钟过去了，":index%2==1?"我都把屏幕挠开了，":"暹罗猫的耐心按分钟算，")+Tag(j)+"还没打勾！回「开始 "+index+"」或「完成 "+index+"」。";
        }else{
            j.Notices=3;
            words=Tag(j)+"还挂在清单上。最后催一遍，忙的话回「推迟 "+index+" 10分钟」。";
        }
        canNotify=now.AddSeconds(18);
        return words+Save();
    }

    const string Digits=@"(?:[0-9]{1,4}|[零〇一二两三四五六七八九十]{1,4})";
    const string DayPart=@"(?:凌晨|清晨|早晨|早上|上午|中午|下午|傍晚|晚上|今晚|今早|今晨|今夜)";
    const string Delay=@"(?<n>"+Digits+@"|半)\s*(?:个)?(?<unit>分钟|分|小时|钟头|秒钟|秒)(?<half>半)?";
    const string Relative=@"^"+Delay+@"\s*(?:以?后|之后|过后|以后|再)";
    const string Absolute=@"^(?<period>"+DayPart+@")?\s*(?<hour>"+Digits+@")\s*"+
        @"(?::\s*(?<minute>"+Digits+@")|[点时](?:钟)?(?:\s*(?<minute>半|一刻|三刻|"+Digits+@")分?)?)";
    const string OtherDay=@"明天|明早|明晚|明日|昨天|昨日|后天|上周|下周|下个|周[一二三四五六日天]|星期|礼拜|每天|每日|每周|每隔|每月|"+
        Digits+@"\s*(?:[年月日号]|[天周]后)|\d+[-/]\d+";
    static readonly string[] Periods={"凌晨","清晨","早晨","早上","上午","中午","下午","傍晚","晚上","今晚","今早","今晨","今夜"};
    static readonly int[] PeriodHour={1,7,8,8,9,12,14,18,19,19,8,8,21};
    static int Number(string text){
        if(String.IsNullOrEmpty(text))return 0;
        int n;if(Int32.TryParse(text,out n))return n;
        string s=text.Replace('两','二').Replace('〇','零');
        if(s.Length>3)return -1;
        const string digits="零一二三四五六七八九";
        if(s.Length==1)return s=="十"?10:digits.IndexOf(s[0]);
        int pos=s.IndexOf('十');
        if(pos<0 && s.Length==2 && s[0]=='零')return digits.IndexOf(s[1]);
        if(pos<0||pos>1||s.Length-pos>2)return -1;
        int tens=pos==0?1:digits.IndexOf(s[0]),ones=pos+1==s.Length?0:digits.IndexOf(s[pos+1]);
        return tens<=0||ones<0?-1:10*tens+ones;
    }
    static int Seconds(Match m){
        string unit=m.Groups["unit"].Value;
        bool hours=unit=="小时"||unit=="钟头";
        int n=Number(m.Groups["n"].Value);
        if(hours&&m.Groups["n"].Value=="半")return 1800;
        if(n<1||(!hours&&m.Groups["half"].Success))return -1;
        return hours?n*3600+(m.Groups["half"].Success?1800:0):unit[0]=='秒'?n:n*60;
    }
    static string Clean(string text){
        return text.Trim().Replace('：',':').Replace('，',',').TrimEnd('。','！','!','~','～',' ');
    }
    static string Strip(string text){
        return Regex.Replace(text.Trim(),@"^(?:(?:请|麻烦|帮我|给我|记得|今天|今日|提醒我一下|提醒一下我|提醒我|叫我|记一下|别忘了|再提醒我|在(?=[0-9零一二三四五六七八九十今早上中下晚凌半])|过(?=[0-9零一二三四五六七八九十半])|[ ,:，])\s*)+","").Trim();
    }
    static string Parse(string raw,DateTime now,DateTime fallback,string previous,out Job job,out bool timed){
        job=null;timed=false;
        if(Regex.IsMatch(raw,OtherDay))return TodayOnly;
        string s=Strip(Clean(raw));
        DateTime due=fallback;
        Match relative=Regex.Match(s,Relative),clock=Regex.Match(s,Absolute);
        if(relative.Success){
            int seconds=Seconds(relative);
            if(seconds<=0)return Check;
            due=now.AddSeconds(seconds);
            timed=true;s=s.Substring(relative.Length);
        }else if(clock.Success){
            int h=Number(clock.Groups["hour"].Value);
            string minute=clock.Groups["minute"].Value;
            int m=minute=="半"?30:minute=="一刻"?15:minute=="三刻"?45:Number(minute);
            string p=clock.Groups["period"].Value;
            if(h<0||h>23||m<0||m>59||Regex.IsMatch(minute,@"^\d{3,}$"))return Check;
            if(p=="中午"){if(h<=3)h+=12;else if(h<11||h>15)return Check;}
            else if(Regex.IsMatch(p,"晚|下午|夜")){if(h<12)h+=12;}
            else if(p!=""&&h>12)return Check;
            else if(h==12&&p=="凌晨")h=0;
            due=now.Date.AddHours(h).AddMinutes(m);
            timed=true;s=s.Substring(clock.Length);
        }else{
            int part=Array.FindIndex(Periods,p=>s.StartsWith(p,StringComparison.Ordinal));
            if(part>=0){due=now.Date.AddHours(PeriodHour[part]);s=s.Substring(Periods[part].Length);timed=true;}
        }
        if(due.Date!=now.Date)return TodayOnly;
        s=Regex.Replace(Strip(s),@"\s+"," ").Trim();
        // Reject ambiguous scheduling instructions instead of treating the
        // unparsed time as part of the task or silently changing the date.
        if(Regex.IsMatch(s,@"[?？]|提醒我|叫我|"+DayPart+@"|"+Digits+@"\s*(?:点|时|:|分钟后|小时后)|^\d+\.\d|^[:：]|^[-至到]\s*\d|^([ap]m)\b|^过.+后")||
           Regex.IsMatch(s,@"^(提醒|提醒一下|任务|计划|我|去|要|待办|帮我|做什么|清单|.+[吗呢么])$"))return Check;
        if(s.Length==0&&previous!=null&&timed)s=previous;
        if(s.Length==0)return Check;
        if(s.Length>MaxTitle)return "一项最多 "+MaxTitle+" 个字，分开写吧。没改动清单喵。";
        job=new Job{Title=s,Due=due,Next=due};
        return null;
    }

    public string Add(string text,DateTime now){
        Ensure(now);
        if(String.IsNullOrWhiteSpace(text))return Help;
        string s=Regex.Replace(Clean(text),@"^(?:我(?:的)?)?(?:今天|今日)(?:的)?(?:工作)?(?:任务|计划|安排|待办)(?:是|如下)?\s*:?\s*","").TrimStart(':',' ', '\n','\r');
        // Drop list markers only at a word boundary, keeping numeric times.
        s=Regex.Replace(s,@"(^|[\r\n,;； ]+)(?:[（(]?\d{1,2}(?:[)）、]|\.(?!\d))|[-•*]\s+)\s*","\n");
        s=Regex.Replace(s,@"(?<=[点时分半刻])\s*,\s*(?=(提醒我|叫我))","");
        string[] parts=Regex.Split(s,@"[\r\n,;；、。]+");
        var batch=new List<Job>();
        int implicitCount=0;
        foreach(string raw in parts){
            if(String.IsNullOrWhiteSpace(raw))continue;
            if(batch.Count+jobs.Count>=MaxCount)return "一天最多安排 "+MaxCount+" 项。这批先没加，给你留条活路喵。";
            DateTime fallback=now.AddMinutes(10+25*implicitCount);
            if(fallback.Date!=day)fallback=now;
            Job j;bool timed;
            string error=Parse(raw,now,fallback,null,out j,out timed);
            if(error!=null)return error;
            if(!timed)implicitCount++;
            if(batch.Concat(jobs).Any(other=>other.Title==j.Title&&other.Due.Hour==j.Due.Hour&&other.Due.Minute==j.Due.Minute))
                return Tag(j)+"在 "+Time(j.Due)+" 已有安排，整批都没重复添加。";
            batch.Add(j);
        }
        if(batch.Count==0)return Check;
        jobs.AddRange(batch);
        return "记下 "+batch.Count+" 项。"+(batch.Any(j=>j.Due<=now)?"已到点的我现在就催。":"到点我来盯。")
            +"\n"+String.Join("\n",batch.Select(Line))+"\n回「开始 "+(jobs.IndexOf(batch[0])+1)+"」专注 25 分钟，做完记得告诉我。"+Save();
    }

    const string TaskWord=@"(?:工作计划|工作安排|计划|任务|待办|日程|清单|安排|目标)";
    const string Today=@"(?:(?:我的?|我)?(?:今天|今日)(?:我的?|的)?)";
    const string TitleMarker=@"(?:"+Today+TaskWord+@"|(?:添加|新增|增加|记下|加个|加一个|记录|新建|记个)(?:一个)?(?:今日|今天)?"+TaskWord+@"|待办|任务|计划)";
    const string Command=@"(?:完成|做完|搞定|打卡|开始|继续|暂停|重开|删除|移除|取消|推迟|延后|稍后提醒)";
    const string Index=@"(?:第|任务|#)?\s*(?<id>"+Digits+@")\s*(?:项|号|个|条)?";
    const string NoMatch="没找到这一项。发「今日计划」核对一下编号，别想蒙混过关。";
    const string Unknown="没改动清单。"+Help;
    Job CurrentOrLast(){
        return last!=null&&last.Open?last:Current();
    }
    Job At(Match m){
        int i=Number(m.Groups["id"].Value);
        return i>0&&i<=jobs.Count?jobs[i-1]:null;
    }
    string Act(Job j,string command,DateTime now,int delay){
        if(j==null)return NoMatch;
        string message;
        if(Regex.IsMatch(command,"删除|移除|取消")){
            jobs.Remove(j);if(last==j)last=null;
            message="已移除"+Tag(j)+"。剩余 "+jobs.Count+" 项，编号已更新。";
        }else if(Regex.IsMatch(command,"完成|做完|搞定|打卡")){
            if(j.State==Mode.Done)return Tag(j)+"早就勾过了，别骗我发两份小鱼干。";
            j.State=Mode.Done;
            message=jobs.TrueForAll(x=>x.State==Mode.Done)?"今天的清单全勾上了！本暹罗批准你来摸摸我。"
                :Tag(j)+"打勾。"+Menu(now)+"，这一下比你点鼠标的其余一千下都值。";
        }else if(command=="重开"){
            j.State=Mode.Pending;j.Due=j.Next=now;j.Notices=0;
            message=Tag(j)+"重新排上了，现在提醒。";
        }else if(j.State==Mode.Done)return Tag(j)+"已完成，想重新安排先发「重开 "+(jobs.IndexOf(j)+1)+"」。";
        else if(command=="暂停"){
            j.State=Mode.Paused;message=Tag(j)+"暂停，回「继续 "+(jobs.IndexOf(j)+1)+"」再开工。";
        }else if(command=="开始"||command=="继续"){
            bool sw=false;
            foreach(Job old in jobs)if(old!=j&&old.State==Mode.Working){old.State=Mode.Paused;sw=true;}
            j.State=Mode.Working;j.Next=now.AddMinutes(25);j.Notices=0;last=j;
            message=(sw?"上一项先暂停。":"")+Tag(j)+"开始专注。"+(j.Next.Date==day?Time(j.Next)+" 我再来问进度。":"今天只盯到午夜。");
        }else{
            if(delay<=0)return "要推迟多久？试试「推迟 "+(jobs.IndexOf(j)+1)+" 10分钟」。";
            DateTime next=now.AddSeconds(delay);
            if(next.Date!=day)return TodayOnly;
            j.State=Mode.Later;j.Next=j.Due=next;j.Notices=0;
            message=Tag(j)+"挪到 "+Time(next)+" 再提醒。我的爪子先收起来。";
        }
        return message+Save();
    }
    string Edit(Match m,DateTime now){
        Job old=At(m);if(old==null)return NoMatch;
        string rest=m.Groups["edit"].Value.TrimStart(' ',':');
        Job parsed;bool timed;
        string error=Parse(rest,now,old.Due,old.Title,out parsed,out timed);
        if(error!=null)return error;
        old.Title=parsed.Title;
        if(timed){old.State=Mode.Pending;old.Due=old.Next=parsed.Due;old.Notices=0;}
        return "改好了。\n"+Line(old)+Save();
    }
    public string Handle(string text,DateTime now){
        if(String.IsNullOrWhiteSpace(text))return null;
        Ensure(now);
        string s=Regex.Replace(Clean(text),@"^(?:(?:喵喵|猫咪|小猫|请|麻烦你|帮我|帮忙|给我|帮我把|把|麻烦|请你)[ ,，]*)+","").Trim();
        string compact=Regex.Replace(s,@"\s+","").TrimEnd('?','？','呀','啦','呢','喵');
        if(Regex.IsMatch(compact,@"^(?:看一下|看看|查看|查询|列出|显示|查一下|打开|还有|我的)?(?:"+
           Today+@"?(?:(?:还)?(?:有|要|应该|需要|得|要去|还要)?(?:做|干)?(?:什么|哪些|啥)(?:事|事情|要做|没做|要干)?(?:要做|没做)?)?"+
           TaskWord+@"(?:清单|列表|是什么|有哪些|还有哪些|还有什么|进度|有啥)?|"+Today+@"(?:还)?(?:有|要|应该|需要|得|要去)?(?:做|干)?(?:什么|哪些|啥)(?:事|事情|要做|没做|要干)?(?:要做|没做)?|进度|待办列表)$"))
            return List(now);
        if(Regex.IsMatch(compact,@"^(?:规划|安排|整理)(?:一下)?(?:我(?:的)?)?(?:今天|今日)(?:的)?(?:任务|计划|工作|日程|安排)$"))
            return jobs.Count==0?Help:List(now);
        if(Regex.IsMatch(compact,@"^(?:计划帮助|提醒帮助|计划用法|怎么记计划|怎么设置提醒)$"))return Help;
        if(Regex.IsMatch(s,@"[?？]|(?:吗|嘛|呢)$")&&Regex.IsMatch(s,@"做完|完成|搞定")){
            var found=jobs.Where(j=>s.Contains(j.Title)).ToArray();
            if(found.Length>0)return String.Join("\n",found.Select(Line));
        }
        // A question with an action verb must never change a card.
        if(Regex.IsMatch(s,@"[?？]|(?:吗|嘛|呢)$") && Regex.IsMatch(s,@"^(?:修改|编辑|清空|确认清空|"+Command+"|"+Index+"|"+TitleMarker+")"))
            return "我没有改动清单。想执行操作时，请直接说「完成 1」这样的短句。";
        if(Regex.IsMatch(compact,@"^清空(?:今日|今天)?(?:计划|任务|待办|清单)$")){
            if(jobs.Count==0)return List(now);
            confirmBefore=now.AddSeconds(60);
            return "会清除今天的全部 "+jobs.Count+" 项。确定就请在一分钟内发「确认清空今日计划」。";
        }
        if(compact=="确认清空今日计划"){
            if(now>confirmBefore)return "没有待确认的操作，清单保留。";
            jobs.Clear();last=null;confirmBefore=DateTime.MinValue;
            return "今日清单已清空。"+Save();
        }
        confirmBefore=DateTime.MinValue;
        Match edit=Regex.Match(s,@"^(?:修改|更改|改动|编辑)\s*"+Index+@"(?:\s*改成|\s*为|\s+|:)(?<edit>.+)$");
        if(edit.Success)return Edit(edit,now);
        string cmd=Regex.IsMatch(s,@"[?？]")?"":compact.TrimEnd('了');
        Match a=Regex.Match(cmd,@"^(?<action>"+Command+@")"+Index+"$");
        if(!a.Success)a=Regex.Match(cmd,@"^"+Index+@"(?:已|已经)?(?<action>"+Command+")$");
        if(a.Success)return Act(At(a),a.Groups["action"].Value,now,600);
        Match later=Regex.Match(s,@"^(?:推迟|延后|稍后提醒|延迟)\s*"+Index+@"(?:\s+|,|:)(?:再)?"+Delay+"$");
        if(later.Success)return Act(At(later),"推迟",now,Seconds(later));
        later=Regex.Match(cmd,@"^(?:(?:推迟|延后|延迟|再等)"+Delay+@"|"+Delay+@"后再提醒我?)$");
        if(later.Success)return Act(CurrentOrLast(),"推迟",now,Seconds(later));
        if(Regex.IsMatch(cmd,@"^(?:稍后提醒我?|等会再提醒我?|晚点提醒我?|等下提醒我?)$"))return Act(CurrentOrLast(),"推迟",now,600);
        if(Regex.IsMatch(cmd,@"^(?:完成|做完|搞定|已经完成|我完成|我做完|我搞定|打卡)$"))
            return Act(CurrentOrLast(),"完成",now,0);
        if(cmd=="继续"&&jobs.Exists(j=>j.State==Mode.Paused))return Act(jobs.Last(j=>j.State==Mode.Paused),"继续",now,0);
        if(Regex.IsMatch(cmd,@"^(?:开始|继续|暂停|开始干活|开工)$")&&jobs.Count>0)
            return Act(CurrentOrLast(),cmd=="暂停"?"暂停":"开始",now,0);

        // Free-form completion only applies to an exact title. No guesswork
        // when two similar titles exist or the message is conversational.
        string title=Regex.Replace(cmd,@"^我(?:已经|已)?","");
        Match completed=Regex.Match(title,@"^(?:(?<name>.+?)(?:已经|已)?(?:完成|做完|搞定)|(?:完成|做完|搞定)了?(?<name>.+))$");
        if(completed.Success){
            var matches=jobs.Where(j=>Regex.Replace(j.Title,@"\s+","")==completed.Groups["name"].Value).ToArray();
            if(matches.Length==1)return Act(matches[0],"完成",now,0);
            if(matches.Length>1)return "清单上有同名任务，请发「完成 编号」。";
        }

        s=Regex.Replace(s,@"^(?:记一下|记住|记下|记录一下|记一记)(?=(?:我的?)?(?:今天|今日))","");
        Match marker=Regex.Match(s,@"^"+TitleMarker+@"(?:的任务|的工作)?(?:是|有以下几项|有|如下|为|包括)?\s*[:，,]?\s*");
        bool reminder=Regex.IsMatch(s,@"提醒我|叫我|设(?:个|一个)?提醒|定个提醒|提醒一下我");
        bool explicitToday=Regex.IsMatch(s,@"^"+Today+@"(?:得|要|打算|准备|需要|想完成|想做)");
        bool likely=marker.Success||reminder||explicitToday||
            Regex.IsMatch(s,@"^(?:"+Today+@"(?:在)?(?:"+DayPart+@")?|"+DayPart+@")"+Digits+@"\s*(?:点|时|:)|^\d{1,2}\s*(?:点|时|:)");
        bool question=Regex.IsMatch(s,@"[？?]|(?:吗|嘛|呢|怎么|什么|如何|怎么样|干嘛|干啥|一下吗|为什么)$");
        if(likely&&!question){
            if(marker.Success){
                string body=s.Substring(marker.Length);
                if(body.Length==0)return List(now);
                if(Regex.IsMatch(body,@"^(请|帮我|我)?(?:怎么|如何|为什么|能不能|有没有|可以|建议|该|应该|需要|要不要|已经|完成了|做好了|是什么)"))return Unknown;
                return Add(body,now);
            }
            if(explicitToday)s=Regex.Replace(s,@"^"+Today+@"(?:得|要|打算|准备|需要|想完成|想做)(?:做(?:以下)?(?:几|[一二两三四五六七八九十0-9]+)?件事|做以下事|做的事是|完成以下任务)?\s*:?","");
            if(!reminder&&Regex.IsMatch(s,@"(?:过|了|完了|好了|做完|已完成|完成了|结束)$"))return explicitToday?null:Unknown;
            s=Regex.Replace(s,@"^(?:设(?:个|一个)?提醒|定个提醒)[: ]?","");
            return Add(s,now);
        }
        if(reminder || Regex.IsMatch(s,@"今日计划|今天的计划|今日待办|今日任务|提醒我|提醒一下|"+
            @"^(?:修改|编辑|添加|删除|完成|开始|暂停|取消|延迟|推迟|延后|打卡|重开|清空|确认清空)\s*(?:任务|计划|今日|#|\d)|"+
            @"^(?:明天|后天|下周|明日|每日|每天|周[一二三四五六日天]).*(?:计划|待办|任务|点|\d:\d)|^\d{1,2}:\d\d\s*"))
            return Regex.IsMatch(s,OtherDay)?TodayOnly:Unknown;
        return null;
    }
}

