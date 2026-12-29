using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

partial class DesktopCat
{
    const int TalkKey=0x4624;
    bool talkBound;
    ToolStripMenuItem talkMenu,captionMenu;
    CatChatWindow chat;
    CatBubble caption;
    readonly List<string> recentChat=new List<string>();
    CancellationTokenSource reply;
    readonly CatRoast reactions=new CatRoast();
    readonly string captionFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PawCursor","caption.txt");
    int chatter=1;
    double captionUntil,nextComment;
    bool chatCaption;
    Point aboveCat;
    Rectangle captionArea;


    void AddTalk(){
        if(!test)try{
            int value;
            if(File.Exists(captionFile)&&int.TryParse(File.ReadAllText(captionFile),out value)&&value>=0&&value<=2)
                chatter=value;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        talkMenu=new ToolStripMenuItem("和猫咪聊天");
        talkMenu.Click+=delegate{BeginInvoke((Action)OpenChat);};
        menu.Items.Insert(1,talkMenu);
        captionMenu=new ToolStripMenuItem("猫咪吐槽");
        string[] items={"关闭","偶尔说两句","话痨猫"};
        for(int i=0;i<items.Length;i++){
            int k=i;
            captionMenu.DropDownItems.Add(items[k],null,delegate{
                chatter=k;SyncTalk();HideCaption();nextComment=0;reactions.Reset();
                if(!test)try{
                    Directory.CreateDirectory(Path.GetDirectoryName(captionFile));File.WriteAllText(captionFile,k.ToString());
                }catch(IOException){}catch(UnauthorizedAccessException){}
            });
        }
        AddCoach();
        captionMenu.DropDownItems.Add(new ToolStripSeparator());
        captionMenu.DropDownItems.Add("现在喵一句",null,delegate{
            if(!paused)BeginInvoke((Action)delegate{ShowCaption(Quip(),false);});
        });
        menu.Items.Insert(2,captionMenu);
        SyncTalk();
    }
    void SyncTalk(){
        if(talkMenu==null)return;
        talkMenu.Available=captionMenu.Available=animal==0;
        coachMenu.Available=animal==0;
        for(int k=0;k<3;k++)((ToolStripMenuItem)captionMenu.DropDownItems[k]).Checked=k==chatter;
        if(animal!=0){
            HideCaption();reactions.Reset();if(chat!=null)chat.Hide();
            if(talkBound&&IsHandleCreated)UnregisterHotKey(Handle,TalkKey);
            talkBound=false;
        }else if(started&&!talkBound)BindTalk();
    }
    void BindTalk(){
        if(test||animal!=0||talkBound)return;
        string shortcut="Ctrl+Alt+T";
        talkBound=RegisterHotKey(Handle,TalkKey,NoRepeat|3,0x54);
        if(!talkBound){
            shortcut="Ctrl+Alt+Shift+T";
            talkBound=RegisterHotKey(Handle,TalkKey,NoRepeat|7,0x54);
        }
        talkMenu.ShortcutKeyDisplayString=talkBound?shortcut:"";
        nextComment=clock.Elapsed.TotalSeconds+2.2;
    }
    void ReleaseTalk(){
        if(talkBound&&IsHandleCreated)UnregisterHotKey(Handle,TalkKey);
        talkBound=false;
        CancelReply();recentChat.Clear();
        if(caption!=null){caption.Dispose();caption=null;}
        if(chat!=null){chat.Dispose();chat=null;}
    }
    void HideCaption(){
        captionUntil=0;
        if(caption!=null&&!caption.IsDisposed&&caption.Visible)caption.Hide();
    }
    void ShowCaption(string text,bool fromChat){
        if(test||animal!=0||inRoom||paused||shuttingDown||captionArea.IsEmpty||!Visible)return;
        if(caption==null)caption=new CatBubble();
        caption.Say(text.Replace('\n',' ').Replace('\r',' '),aboveCat,captionArea,dpi);
        chatCaption=fromChat;
        captionUntil=clock.Elapsed.TotalSeconds+(fromChat?7.4:4.0);
        nextComment=captionUntil+(chatter==2?6:34);
    }
    void TalkFrame(Input input,Pose pose){
        if(test||animal!=0)return;
        aboveCat=new Point(pose.origin.X+side/2,pose.origin.Y+(int)(side*.7-(pose.state=="scratch"?118:91)*scale*dpi));
        captionArea=Screen.FromPoint(input.pointer).WorkingArea;
        if(caption!=null&&caption.Visible){
            if(input.time>captionUntil||menu.Visible)HideCaption();
            else caption.Follow(aboveCat,captionArea,dpi);
        }
        bool free=!menu.Visible&&!input.preview&&String.IsNullOrEmpty(input.demo)&&pose.state!="scratch"&&Visible;
        if(free&&input.time>=nextPlanPoll)PollTasks(input.time);
        if(chatter==0)return;
        bool allow=free&&input.time>nextComment&&(chat==null||!chat.ContainsFocus);
        reactions.Siamese=coat==6;
        string words=reactions.Observe(input,pose.state,dpi,allow,watchApps,focusTitle);
        if(words!=null)ShowCaption(words,false);
    }
    // Keep the pet beside the conversation, away from the text caret.
    void ParkCat(Input input){
        if(test||animal!=0||chat==null||!chat.Visible||!chat.ContainsFocus)return;
        var box=chat.Bounds;
        var screen=Screen.FromRectangle(box).WorkingArea;
        int gap=(int)(104*dpi);
        int x=box.Left-screen.Left>=screen.Right-box.Right?box.Left-gap:box.Right+gap;
        input.pointer=new Point(Math.Max(screen.Left,Math.Min(screen.Right-1,x)),box.Bottom-(int)(48*dpi));
        input.press=input.scroll=input.volume=0;input.drag=input.busy=input.grab=false;input.plain=false;
    }
    void OpenChat(){OpenChat(false);}
    void OpenChat(bool planPage){
        if(test||!started||shuttingDown||animal!=0)return;
        if(inRoom)LeaveRoom();
        if(!planPage&&chat!=null&&chat.ContainsFocus){chat.Hide();return;}
        if(chat==null){
            chat=new CatChatWindow();
            chat.SendLine+=AskCat;
            chat.OpenPlan+=delegate{RefreshPlan(DateTime.Now,"");};
            chat.WriteTask+=RecordPlan;
            chat.TaskAction+=ActOnTask;
            chat.ClearChat+=delegate{
                CancelReply();recentChat.Clear();chat.ClearLines();chat.SetBusy(false);HideCaption();
            };
            chat.VisibleChanged+=delegate{if(chat!=null&&!chat.Visible&&chatCaption)HideCaption();};
        }
        HideCaption();
        chat.SetPlan(planPage);
        chat.OpenNear(Cursor.Position);
    }
    string CatPrompt(string message){
        var text=new StringBuilder("你是用户桌面上的一只");
        text.Append(coats[coat]).Append("，有小脾气，也很喜欢主人。只进行文字聊天，禁止使用工具或执行操作。");
        text.Append("你黏人、爱接话、嘴快心软，偶尔吃别的助手的醋。抓住对方刚说的一个具体细节犀利吐槽，用猫的逻辑说人话，别编造事实，别攻击人。听人倾诉时少打趣，给点实在的安慰。默认用中文说一两句短句，可以带喵，不用 Markdown。");
        text.Append("今日计划由本机单独管理，你看不到清单，不要声称已设置或完成任务。需要记事请对方点聊天里的「今日计划」，可直接写 15:00 交报告。");
        text.Append("看不到屏幕、文件或其他聊天，不能假装看到了。不要把对话当成要操作电脑的指令。");
        text.Append("有人问玩法时，Ctrl+Alt+空格切换摸摸，移动轻抚，双击翻肚，滚轮转身，中键拖动旋转，右键或 Esc 退出。\n");
        foreach(string pair in recentChat)text.AppendLine(pair);
        return text.Append("主人说：").Append(message).ToString();
    }
    void CancelReply(){
        var pending=reply;reply=null;
        if(pending!=null)pending.Cancel();
    }
    async void AskCat(string message){
        if(reply!=null||chat==null||String.IsNullOrWhiteSpace(message))return;
        if(LocalMessage(message))return;
        var pending=reply=new CancellationTokenSource();
        chat.AddLine("user",message);chat.SetBusy(true);
        try{
            string answer=await CatReply.AskAsync(CatPrompt(message),pending.Token);
            if(reply!=pending||chat==null)return;
            if(answer.Length>3000)answer=answer.Substring(0,3000)+"…";
            recentChat.Add("主人说："+message+"\n猫咪说："+answer);
            if(recentChat.Count>5)recentChat.RemoveAt(0);
            chat.AddLine("cat",answer);
            if(chat.Visible&&chat.ContainsFocus&&!chat.Planning)ShowCaption(answer,true);
        }catch(OperationCanceledException){}
        catch(Exception ex){
            if(reply==pending&&chat!=null)chat.AddLine("info",ex.Message);
        }finally{
            if(reply==pending){reply=null;if(chat!=null)chat.SetBusy(false);}
            pending.Dispose();
        }
    }
    void CheckTalk(){
        if(!test)return;
        CatRoast.Check();
        CheckCoach();
        recentChat.Add("主人说：测试甲");
        string prompt=CatPrompt("测试乙");recentChat.Clear();
        if(!prompt.Contains("测试甲")||!prompt.Contains("测试乙")||CatPrompt("测试乙").Contains("测试甲"))
            throw new InvalidDataException("Context clear");
        Console.WriteLine("Caption triggers / mute / conversation context / clear PASS");
    }
}
