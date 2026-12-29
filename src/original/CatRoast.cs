using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

partial class DesktopCat
{
    // Purely local commentary. Retain the coarse class of ONE foreground app.
    // Never keep its title, name, files, text, keys or a list of visited sites.
    sealed class CatRoast
    {
        enum Scene {
            Skip,Unknown,Desktop,Folder,Web,Video,Social,Shopping,Music,Game,Chat,Meeting,
            Mail,Word,Sheet,Deck,PDF,CAD,Design,Edit,Code,Terminal,AI,Note,Research,Archive
        }
        [StructLayout(LayoutKind.Sequential)]
        struct LastInput { public uint size,tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput value);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);

        static Scene App(string name){
            switch(name.ToLowerInvariant()){
                case "explorer":return Scene.Folder;
                case "pawcursor":case "meowse":case "shellexperiencehost":case "startmenuexperiencehost":case "searchhost":
                case "textinputhost":case "lockapp":case "searchapp":case "applicationframehost":return Scene.Skip;
                case "chrome":case "msedge":case "firefox":case "brave":case "opera":case "360se":case "360chrome":
                case "vivaldi":case "qqbrowser":case "arc":case "zen":case "browser":return Scene.Web;
                case "bilibili":case "douyin":case "vlc":case "mpv":case "potplayermini64":case "potplayermini":
                case "iqiyi":case "qqlive":case "youku":case "mpc-hc64":return Scene.Video;
                case "spotify":case "cloudmusic":case "qqmusic":case "foobar2000":case "applemusic":return Scene.Music;
                case "league of legends":case "valorant-win64-shipping":case "genshinimpact":case "yuanshen":
                case "starrail":case "cs2":case "dota2":case "overwatch":case "titanfall2":case "factorio":
                case "stardew valley":case "eldenring":case "wow":case "minecraft.windows":return Scene.Game;
                case "wechat":case "weixin":case "qq":case "tim":case "slack":case "discord":case "telegram":
                case "wework":case "dingtalk":case "lark":case "feishu":case "ms-teams":case "teams":return Scene.Chat;
                case "zoom":case "wemeetapp":case "wemeet":case "webex":return Scene.Meeting;
                case "olk":case "outlook":case "thunderbird":case "foxmail":return Scene.Mail;
                case "winword":case "wps":case "writer":return Scene.Word;
                case "excel":case "et":return Scene.Sheet;
                case "powerpnt":case "wpp":return Scene.Deck;
                case "acrobat":case "acrord32":case "foxitpdfreader":case "foxitreader":case "wpspdf":
                case "sumatrapdf":case "pdfxedit":return Scene.PDF;
                case "acad":case "sldworks":case "ugraf":case "inventor":case "revit":case "freecad":case "catia":
                case "cnext":case "zwcad":case "sketchup":case "fusion360":case "creoagent":return Scene.CAD;
                case "blender":case "photoshop":case "illustrator":case "figma":case "krita":case "mspaint":
                case "inkscape":case "paintdotnet":case "indesign":case "coreldrw":return Scene.Design;
                case "capcut":case "jianyingpro":case "resolve":case "adobe premiere pro":case "afterfx":return Scene.Edit;
                case "code":case "code - insiders":case "devenv":case "cursor":case "windsurf":case "pycharm64":
                case "idea64":case "rider64":case "webstorm64":case "clion64":case "sublime_text":case "eclipse":
                case "notepad++":case "matlab":case "rstudio":case "goland64":case "zed":return Scene.Code;
                case "windowsterminal":case "powershell":case "pwsh":case "cmd":case "mintty":case "wezterm-gui":
                case "conhost":case "mobaxterm":case "xshell":return Scene.Terminal;
                case "codex":case "chatgpt":case "claude":case "doubao":return Scene.AI;
                case "obsidian":case "notion":case "onenote":case "typora":case "notepad":case "yuque":return Scene.Note;
                case "zotero":case "endnote":case "mendeley reference manager":return Scene.Research;
                case "winrar":case "7zfm":case "bandizip":return Scene.Archive;
                default:return Scene.Unknown;
            }
        }
        // Only enabled by the distinct browser-title opt-in. Prefer brand
        // separators to free keywords such as "game" in a search query.
        static bool Has(string text,params string[] tags){
            foreach(string tag in tags)if(text.IndexOf(tag,StringComparison.OrdinalIgnoreCase)>=0)return true;
            return false;
        }
        static Scene Browser(string title){
            if(Has(title," - YouTube","YouTube - ","_哔哩哔哩","哔哩哔哩 (゜","_bilibili"," - 抖音","抖音 - 记录","_腾讯视频"," - 优酷"," - Netflix"))return Scene.Video;
            if(Has(title," - 小红书","小红书 - "," - 微博","微博 – "," / X - "," - 知乎"," - Reddit"," - Instagram"))return Scene.Social;
            if(Has(title," - 京东","_京东"," - 淘宝","-淘宝网","-tmall.com"," - 闲鱼"," - Amazon.com"))return Scene.Shopping;
            if(Has(title," - 飞书云文档"," - 腾讯文档"," - Google Docs"," - Word Online"," - 石墨文档"))return Scene.Word;
            if(Has(title," - Google Sheets"," - Google 表格"," - Excel Online"))return Scene.Sheet;
            if(Has(title," - Google Slides"," - Google 幻灯片"))return Scene.Deck;
            if(Has(title," - Outlook"," - Gmail"," - 网易邮箱"," - QQ邮箱"))return Scene.Mail;
            if(Has(title," - Figma"," – Figma"," - Canva"))return Scene.Design;
            if(Has(title," - GitHub","GitHub - "," · GitHub"," - Stack Overflow"))return Scene.Code;
            if(Has(title,"ChatGPT - "," - ChatGPT"," - Claude"," - DeepSeek"," - Gemini"))return Scene.AI;
            if(Has(title,".pdf - ",".pdf — "))return Scene.PDF;
            return Scene.Web;
        }
        uint pid;
        IntPtr window,processWindow;
        Scene process;
        bool siteHints;
        public bool SiteHints {
            get{return siteHints;}
            set{if(value!=siteHints){siteHints=value;Reset();}}
        }
        public bool Siamese=true;
        Scene Foreground(out IntPtr h){
            h=GetForegroundWindow();
            uint id;
            if(h==IntPtr.Zero||GetWindowThreadProcessId(h,out id)==0||id==0)return Scene.Skip;
            if(id!=pid || h!=processWindow){
                try{
                    using(var app=Process.GetProcessById((int)id))process=App(app.ProcessName);
                    pid=id;processWindow=h;
                }catch(ArgumentException){return Scene.Skip;}
                 catch(InvalidOperationException){return Scene.Skip;}
                 catch(Win32Exception){return Scene.Skip;}
                 catch(NotSupportedException){return Scene.Skip;}
            }
            if(process==Scene.Folder){
                var kind=new StringBuilder(64);
                GetClassName(h,kind,kind.Capacity);
                switch(kind.ToString()){
                    case "CabinetWClass":case "ExploreWClass":return Scene.Folder;
                    case "Progman":case "WorkerW":return Scene.Desktop;
                    default:return Scene.Skip; // taskbar / notification area
                }
            }
            if(process==Scene.Web && siteHints){
                var transient=new StringBuilder(384);
                uint owner;
                if(GetWindowThreadProcessId(h,out owner)!=0 && owner==id && GetWindowText(h,transient,transient.Capacity)>0)
                    return Browser(transient.ToString());
            }
            return process;
        }

        readonly Random rng=new Random();
        readonly List<string> recent=new List<string>(5);
        readonly Queue<double> switched=new Queue<double>();
        readonly Dictionary<Scene,double> spoken=new Dictionary<Scene,double>();
        Scene scene;
        Point previous;
        int clicks,scrolls,hour;
        bool first=true,enabled,returned,idleSpoken;
        double sampleAt,lastAt,sceneAt,activeAt,observedAt,nextFocus,nextNight,clickAt,scrollAt,dragAt,waitAt,fast,idle;
        public void Reset(){
            pid=0;window=processWindow=IntPtr.Zero;first=true;scene=process=Scene.Unknown;
            switched.Clear();spoken.Clear();recent.Clear();
            clicks=scrolls=0;fast=idle=0;returned=idleSpoken=false;
        }
        void Track(double t,Scene current,IntPtr h,double idleSeconds,int localHour){
            hour=localHour;
            if(idle>=105 && idleSeconds<=3)returned=true;
            if(idleSeconds>=10)returned=false;
            idle=idleSeconds;
            if(idle<2)idleSpoken=false;
            if(idle>70){activeAt=t;switched.Clear();}
            if(current==Scene.Skip){
                if(t-observedAt>14){scene=Scene.Unknown;window=IntPtr.Zero;}
                return;
            }
            if(window!=IntPtr.Zero && h!=window)switched.Enqueue(t);
            while(switched.Count>0 && switched.Peek()<t-16)switched.Dequeue();
            if(scene!=current){scene=current;sceneAt=activeAt=t;}
            window=h;observedAt=t;
        }
        public string Observe(Input p,string pose,double dpi,bool allow,bool activityEnabled,string focus){
            double t=p.time;
            if(enabled!=activityEnabled || t-lastAt>5 || t<lastAt)Reset();
            enabled=activityEnabled;
            if(first){
                previous=p.pointer;first=false;sampleAt=dragAt=waitAt=activeAt=sceneAt=t;
                nextFocus=t+1200;nextNight=t+180;
            }
            if(activityEnabled && t>=sampleAt){
                sampleAt=t+1.25;
                var info=new LastInput{size=8};
                double seconds=GetLastInputInfo(ref info)?unchecked((uint)Environment.TickCount-info.tick)/1000.0:0;
                IntPtr h;
                Scene current=Foreground(out h);
                Track(t,current,h,seconds,DateTime.Now.Hour);
            }
            lastAt=t;
            return React(p,pose,dpi,allow,focus);
        }
        string React(Input p,string pose,double dpi,bool allow,string focus){
            double t=p.time;
            if(p.reset){previous=p.pointer;clicks=scrolls=0;fast=0;dragAt=waitAt=t;}
            double speed=(Math.Abs((double)previous.X-p.pointer.X)+Math.Abs((double)previous.Y-p.pointer.Y))/Math.Max(.5,dpi);
            previous=p.pointer;
            fast=fast*Math.Exp(-p.dt*2)+Math.Min(170,speed);
            if(!p.drag)dragAt=t;
            if(!p.busy)waitAt=t;
            if(t-clickAt>1.25)clicks=0;
            if(t-scrollAt>1.1)scrolls=0;
            if(p.press==1){clicks++;clickAt=t;}
            if(p.scroll!=0){scrolls+=(int)Math.Min(4,Math.Max(1,Math.Abs((long)p.scroll)/120));scrollAt=t;}
            if(!allow)return null;

            if(returned){returned=false;return TaskLine(focus)??Pick("哟，舍得回来啦？椅子已经归我了。","你可算回来了。我这句喵憋了好久。");}
            if(idle>=55 && !idleSpoken){
                idleSpoken=true;
                return Pick("不动了？那我先试试键盘暖不暖。","比谁更能躺？你这是在挑战专业选手。","你一安静，我就想去你耳边开个嗓。");
            }
            if(idle>=55)return null;
            if(switched.Count>=4 && t-switched.Peek()<=16){
                switched.Clear();
                if(!String.IsNullOrEmpty(focus))return "切这么多窗口，哪个藏着"+TaskName(focus)+"？";
                return Pick("每个窗口都分到你三秒了，轮到我了吗？","切了这么多窗口，逮着一只老鼠没？","你切窗口的手速，倒是很像在干大事。","别切了，我两只眼睛都快各看各的了。");
            }
            if(p.press==1 && clicks>=4){
                clicks=0;
                if(scene==Scene.Sheet)return Pick("格子跟你有仇？点个总数给我看看。","戳穿这个格子，数字也不会自己对上。");
                return Pick("别敲了，里头没人。只有一只加班的猫。","你再点快点，我就按次收罐头了。","点这么狠，鼠标欠你几条鱼？","我踩奶都没你这么急。");
            }
            if(p.scroll!=0 && scrolls>=4){
                scrolls=0;
                if(scene==Scene.PDF||scene==Scene.Word||scene==Scene.Research)return Pick("翻这么快，知识得会瞬移才能进脑子。","慢点。刚才那一页，你俩算是见过了。","翻页不算读完，舔盖也不算吃罐头。");
                if(scene==Scene.Sheet)return Pick("滚轮都快冒烟了，要不试试筛选？","这么多行，大概只有最后一行肯说实话。");
                if(scene==Scene.Social||scene==Scene.Video)return TaskLine(focus)??Pick("下一个。再下一个。你俩谁在遛谁？","你刷得倒是快。轮到我上镜了吗？");
                return Pick("再滚快点，我给你配个走马灯的锣。","滑这么快，刚才那行字认识你吗？","我的尾巴只摆两下，你已经翻完一生了。");
            }
            if(p.busy && t-waitAt>2.8){
                waitAt=t;
                return Pick("它转圈，你发呆。全家只有我在上班。","它在想。我也在想，为什么饭还没来。","再转两圈，我就伸爪给它刹个车。");
            }
            if(p.drag && t-dragAt>3){
                dragAt=t;
                return Pick("抓了这么久，要我上嘴叼吗？","舍不得松手？当初抱我可没这么久。");
            }
            if(p.volume!=0)return p.volume<0?"你能关小音量，我照样能贴着你喵。":"想听高音？早说，我天生会这一口。";
            if(t>nextNight && (hour>=23||hour<5) && enabled){
                nextNight=t+2700;
                return Pick("我是夜行动物，你的理由呢？","这个点还不睡，明早可别把我当闹钟。","保存，关机，给我腾半个枕头。");
            }
            if(t>nextFocus && t-activeAt>=1200 && scene!=Scene.Unknown){
                nextFocus=t+1200;
                return Pick("盯了二十分钟，该看远处了。比如远处的我。","二十分钟了，伸个懒腰。动作我示范。");
            }
            double next;
            if(scene!=Scene.Unknown && t-sceneAt>=4 && t-observedAt<2 && idle<32 &&
               (!spoken.TryGetValue(scene,out next)||t>=next)){
                spoken[scene]=t+150;
                return Comment(scene,focus);
            }
            if(fast>960 && speed>20){
                fast=0;
                return Pick("你在画符？这次要召唤哪个截止日期？","慢点，追光点也要算工时。","你遛鼠标比陪我玩认真多了。");
            }
            if(p.press==2)return Pick("点右键也没有「替我做完」这一项。","右键找捷径？我最会抄近道，踩键盘。");
            if(p.press==3)return "要两只爪子一起上？加钱，按罐头算。";
            if(p.press==1 && pose=="knead")return "这团毛线交给我。你手上那团呢？";
            return null;
        }

        public string Now(string focus,bool activityEnabled){
            Scene current=Scene.Unknown;
            if(activityEnabled){
                if(enabled && lastAt-observedAt<=14)current=scene;
                else{
                    IntPtr h;
                    current=Foreground(out h);
                }
            }
            return Comment(current,focus);
        }
        static string TaskName(string text){
            var s=new StringInfo(text.Trim());
            return "「"+(s.LengthInTextElements>13?s.SubstringByTextElements(0,12)+"…":s.String)+"」";
        }
        string TaskLine(string focus){
            if(String.IsNullOrWhiteSpace(focus))return null;
            return Pick("＊还在清单上。你俩打算冷战到几点？","要不先碰一下＊？爪子先借你用。","还记得＊吗？它刚才打听你去哪儿了。").Replace("＊",TaskName(focus));
        }
        string Pick(params string[] lines){
            // Store only fixed templates. If every line is recent, prefer
            // the oldest even in a category with only two choices.
            int start=rng.Next(lines.Length),oldest=recent.Count;
            string result=lines[start];
            for(int n=0;n<lines.Length;n++){
                string candidate=lines[(start+n)%lines.Length];
                int rank=recent.IndexOf(candidate);
                if(rank<oldest){result=candidate;oldest=rank;}
                if(rank<0)break;
            }
            recent.Remove(result);
            if(recent.Count>=5)recent.RemoveAt(0);
            recent.Add(result);
            return result;
        }
        string Comment(Scene kind,string focus){
            if(!String.IsNullOrWhiteSpace(focus) && (kind==Scene.Video||kind==Scene.Game||kind==Scene.Shopping||kind==Scene.Social)){
                string name=TaskName(focus);
                if(kind==Scene.Game)return Pick("这局打完，换你带＊通关。","你接的任务里，我只认＊。").Replace("＊",name);
                if(kind==Scene.Shopping)return Pick("购物车能装下＊吗？今天包完成吗？","挑完我的罐头，记得去做＊。").Replace("＊",name);
                if(kind==Scene.Video)return Pick("这段跟＊有关？我竖起耳朵听你解释。","片尾有彩蛋？比如＊自动完成？").Replace("＊",name);
                return Pick("刷到＊了吗？没刷到就自己动手。","你再划两下，看看＊会不会来捞你。").Replace("＊",name);
            }
            switch(kind){
                case Scene.Sheet:return Pick("把我的罐头列为固定支出。别合并，按顿算。","表格有那么多行，你今天能勾掉几行？","格子排得挺齐。数字对不上可别怪我踩的。","预算留一列给猫。公式很简单，只加不减。");
                case Scene.Word:return Pick("先把结论敲出来。字号不会替你交稿。","要是写不出开头，第一句先夸我。","你写「原则上」，我就理解为「罐头没了」。","敢把文件命名为最终版吗？我赌一条鱼。");
                case Scene.Deck:return Pick("先把这一页想说的话说给我听。限一声喵。","再加一段飞入动画，我就飞进去挠它。","一页一个重点就够了。比如我，下一页还是我。","答应我，别让渐变色扛起整场汇报。");
                case Scene.PDF:return Pick("PDF 这么安静，我怀疑它在等你先认输。","先找结论。封面那几个大字我也能盯半天。","要是能把 PDF 压在枕头下读懂就好了。");
                case Scene.Research:return Pick("收一篇算一篇，读一篇才算你的。","文献库这么大，今晚挑哪篇陪你睡？","我也会囤，区别是我的小鱼干真吃了。");
                case Scene.CAD:return Pick("画图记得标单位。我上次的窝差点按毫米做。","图纸留条缝，我要从这里钻过去。","再精密的装配，也得给猫毛留点公差。");
                case Scene.Design:return Siamese?Pick("想配色？看我。奶油底、焦糖脸、冰蓝眼。","画布上要是缺个视觉中心，我可以坐上去。","吸色管借你，别戳我蓝眼睛。"):Pick("画布上要是缺个视觉中心，我可以坐上去。","你负责设计，我负责走过键盘制造惊喜。");
                case Scene.Edit:return Pick("片头别磨太久。我等开饭都没耐心看广告。","剪掉废话，留着我的呼噜。观众懂的。","时间线这么长，有我几秒特写？");
                case Scene.Code:return Pick("先跑一遍。代码看起来乖，跟我一样不可信。","能复现吗？不能的话，我先把爪子收回去。","别叫它临时方案，我怕它活得比项目还久。","你写个测试，我保证不踩回车。暂时。");
                case Scene.Terminal:return Pick("回车前再瞅一眼。这次我可没碰键盘。","黑底白字，气势很足。哪一行能开饭？","让它先跑。你过来，给我挠两下。");
                case Scene.AI:return Pick("又找别的助手？行，它干活，我验收。","它会写方案，我会在方案上踩脚印。分工明确。","问它之前先想好，什么结果才算交差。","它说得再漂亮，你也得亲手验一下货。");
                case Scene.Note:return Pick("写在笔记里和做完，差着一只执行力很强的猫。","先记一件最要紧的。我投喂猫一票。","记完就干第一条。别给清单搭豪宅了。");
                case Scene.Archive:return Pick("文件能压缩，工期这事你再想想。","多套几层压缩包，我都快闻不到鱼味了。");
                case Scene.Folder:return Pick("要不要我闻闻，哪份才是最终版？","文件夹也会筑巢？给我留个能趴的。","真找不到就搜一下，我平时靠闻。");
                case Scene.Desktop:return Pick("桌面这么大，怎么连个纸箱都不给我摆？","到桌面啦。想好先开哪个，别全开。","你找图标，我蹲这里逮鼠标。");
                case Scene.Web:return Pick("打开网页之前想找什么？别忘了，等会儿我考你。","资料查到能动笔就停。别把全网搬回窝。","收藏之前先问一句，明天还认得它吗？","我数到三，告诉我你来浏览器干嘛的。");
                case Scene.Social:return Pick("刷到猫可以停，别的先放放。","再划两下，看看有没有人替你把活干了。","你看别人过日子，谁来陪我过日子？");
                case Scene.Video:return Pick("这段看完就关？我把这句话录进猫族史册了。","要是又看别的猫，我可要坐屏幕中间了。","片尾字幕里给我加一行，陪看兼监工。");
                case Scene.Shopping:return Pick("购物车里有我的份吗？没有就冷静一下。","包邮还差多少？罐头正好凑个整。","你负责比价，我负责拆箱。箱子归我。");
                case Scene.Music:return Pick("主唱的位置给我留着。高音我来。","谁的歌能比我凌晨四点那一嗓子动人？","听歌可以，别忘了给呼噜声留条音轨。");
                case Scene.Game:return Pick("游戏里肯接支线，现实里的主线呢？","这关你来打。我负责在关键时刻挡视野。","一局有多久？按人类时间算，别糊弄猫。");
                case Scene.Meeting:return Pick("开麦前给个信号。我看看要不要发表意见。","散会前问清楚谁来做。别一不小心又是你。","会议能短到一声喵说完吗？我可以代劳。");
                case Scene.Chat:return Pick("回完消息记得回来。我没发红点，但我会叫。","跟人类聊得来吗？不行换我，我能一直喵。","打字之前想想，这事值得再拉个群吗？");
                case Scene.Mail:return Pick("要是写了「见附件」，就再看一眼附件。","抄送再多人，也得有一个知道自己要干嘛。","先把诉求写第一行，大家的耐心跟我差不多。");
                default:
                    if(!String.IsNullOrWhiteSpace(focus))return TaskLine(focus);
                    return Siamese?Pick("我脸黑是天生的。你打算拿什么理由拖到明天？","本暹罗有两个音量，响，和贴着你响。","别只看我蓝眼睛。今日计划呢？","你需要一点压力吗？我正好想磨爪。"):Pick("想听实话？先交一条鱼。","你需要一点压力吗？我正好想磨爪。","喵。今日计划呢？拿来给我押个爪印。");
            }
        }

        public static void Check(){
            // Virtual activity only. No calls to any native API.
            var cat=new CatRoast();
            var p=new Input{time=1,dt=.04,press=1};
            string words=null;
            for(int i=0;i<4;i++){p.time+=.12;words=cat.React(p,"idle",1,true,null);}
            if(String.IsNullOrEmpty(words))throw new InvalidDataException("Rapid click caption");
            p.press=0;p.scroll=480;
            if(cat.React(p,"idle",1,false,null)!=null||cat.React(p,"idle",1,true,null)==null)
                throw new InvalidDataException("Muted scroll caption");
            p.scroll=0;p.time=70;
            cat.Track(70,Scene.Word,new IntPtr(1),0,12);
            if(cat.React(p,"idle",1,true,null)!=null)throw new InvalidDataException("Typing is not idle");
            cat.Track(70,Scene.Word,new IntPtr(1),57,12);
            if(cat.React(p,"idle",1,true,null)==null || cat.React(p,"idle",1,true,null)!=null)
                throw new InvalidDataException("Idle caption");
            for(int i=1;i<=5;i++)cat.Track(70+i,Scene.Word,new IntPtr(i),0,12);
            p.time=75;
            if(!cat.React(p,"idle",1,true,"验收").Contains("验收"))throw new InvalidDataException("Window switches");
            if(App("EXCEL")!=Scene.Sheet||App("acad")!=Scene.CAD||App("PawCursor")!=Scene.Skip||App("Meowse")!=Scene.Skip||
               Browser("某片段 - YouTube - Google Chrome")!=Scene.Video||Browser("隐私 - Google Chrome")!=Scene.Web||
               cat.SiteHints || !cat.Comment(Scene.Game,"核对清单").Contains("核对清单"))
                throw new InvalidDataException("Local context");
            foreach(Scene s in Enum.GetValues(typeof(Scene)))if(String.IsNullOrEmpty(cat.Comment(s,null)))
                throw new InvalidDataException("Empty caption");
            string last=null;
            for(int i=0;i<20;i++){
                string line=cat.Comment(Scene.Video,"临时任务");
                if(line==last || !line.Contains("临时任务") || cat.recent.Contains(line))
                    throw new InvalidDataException("Template history");
                last=line;
            }
            Console.WriteLine("Local activity / captions / idle / mute / task context PASS");
        }
    }
}
