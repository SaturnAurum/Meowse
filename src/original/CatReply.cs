using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// One isolated request per process. The caller owns the prompt and any
// conversation state. Never pass a prompt on the command line or in a file.
internal static class CatReply
{
    const string Family="OpenAI.Codex_2p2nqsd0c76g0";
    const int MoreSpace=122;
    const string Arguments="exec --ephemeral --skip-git-repo-check --ignore-user-config "+
        "--sandbox read-only --no-read-memories --no-subagents --web-search disabled "+
        "--disable shell_tool --disable apps --disable plugins --disable computer_use "+
        "--disable image_generation --disable hooks --disable view_image --disable shell_snapshot "+
        "--disable code_mode --disable host_skills_read --disable tool_search "+
        "--disable request_permissions_tool --disable standalone_web_search --effort low --color never -";

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint chars,IntPtr buffer);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string name,ref uint chars,StringBuilder path);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr CreateJobObject(IntPtr security,string name);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job,uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    // Resolve the registered package, even when Explorer did not inherit the
    // application's PATH. Never execute an arbitrary codex.exe in the cwd.
    static string Executable()
    {
        uint n=0,chars=0;
        if(GetPackagesByPackageFamily(Family,ref n,IntPtr.Zero,ref chars,IntPtr.Zero)!=MoreSpace)
            return null;
        IntPtr names=IntPtr.Zero,buffer=IntPtr.Zero;
        try{
            names=Marshal.AllocHGlobal(checked((int)n*IntPtr.Size));
            buffer=Marshal.AllocHGlobal(checked((int)chars*2));
            if(GetPackagesByPackageFamily(Family,ref n,names,ref chars,buffer)!=0)return null;
            string selected=null;
            Version newest=null;
            for(int i=0;i<n;i++){
                string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size));
                string[] fields=name.Split('_');
                Version v;
                if(fields.Length!=5 || !Version.TryParse(fields[1],out v) || (newest!=null && v<=newest))continue;
                uint len=0;
                if(GetPackagePathByFullName(name,ref len,null)!=MoreSpace)continue;
                var path=new StringBuilder(checked((int)len));
                if(GetPackagePathByFullName(name,ref len,path)!=0)continue;
                string exe=Path.Combine(path.ToString(),"app","resources","codex.exe");
                if(!File.Exists(exe))continue;
                selected=exe;newest=v;
            }
            return selected;
        }finally{
            Marshal.FreeHGlobal(buffer);
            Marshal.FreeHGlobal(names);
        }
    }

    static ProcessStartInfo Child(string exe,string directory)
    {
        var utf8=new UTF8Encoding(false);
        var info=new ProcessStartInfo(exe,Arguments){
            WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true,
            WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=utf8,StandardErrorEncoding=utf8
        };
        foreach(string key in new[]{"CODEX_THREAD_ID","CODEX_PARENT_THREAD_ID","CODEX_TURN_ID","CODEX_SESSION_ID"})
            info.EnvironmentVariables.Remove(key);
        try{
            Uri proxy=WebRequest.GetSystemWebProxy().GetProxy(new Uri("https://chatgpt.com/"));
            if(proxy!=null && proxy.Scheme==Uri.UriSchemeHttp && proxy.IsLoopback && proxy.UserInfo.Length==0)
                info.EnvironmentVariables["HTTPS_PROXY"]=proxy.GetLeftPart(UriPartial.Authority);
        }catch(WebException){}catch(InvalidOperationException){}
        return info;
    }

    static void Stop(Process p,IntPtr job)
    {
        if(job!=IntPtr.Zero && TerminateJobObject(job,1))return;
        try{if(!p.HasExited)p.Kill();}
        catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }

    static string Run(string prompt,CancellationToken token)
    {
        string exe=Executable();
        if(exe==null)return null;
        string dir=Path.Combine(Path.GetTempPath(),"Meowse-"+Guid.NewGuid().ToString("N"));
        var info=Child(exe,dir);
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(dir);
        try{
            using(var p=new Process{StartInfo=info}){
                if(!p.Start())throw new InvalidOperationException();
                IntPtr job=IntPtr.Zero;
                try{
                    job=CreateJobObject(IntPtr.Zero,null);
                    if(job!=IntPtr.Zero && !AssignProcessToJobObject(job,p.Handle)){
                        CloseHandle(job);job=IntPtr.Zero;
                    }
                    using(token.Register(()=>Stop(p,job))){
                        token.ThrowIfCancellationRequested();
                        // Drain both pipes concurrently. Diagnostics may echo
                        // the user's input and are never shown or retained.
                        var output=p.StandardOutput.ReadToEndAsync();
                        var errors=p.StandardError.BaseStream.CopyToAsync(Stream.Null);
                        byte[] bytes=Encoding.UTF8.GetBytes(prompt);
                        using(var input=p.StandardInput.BaseStream)input.Write(bytes,0,bytes.Length);
                        p.WaitForExit();
                        Task.WaitAll(new Task[]{output,errors},token);
                        token.ThrowIfCancellationRequested();
                        if(p.ExitCode!=0 || String.IsNullOrWhiteSpace(output.Result))
                            throw new InvalidOperationException();
                        return output.Result.Trim();
                    }
                }finally{
                    Stop(p,job);
                    if(job!=IntPtr.Zero)CloseHandle(job);
                    try{p.WaitForExit(1500);}catch(InvalidOperationException){}
                }
            }
        }finally{
            // Only remove this invocation's empty working directory.
            try{Directory.Delete(dir,false);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    public static async Task<string> AskAsync(string prompt,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(String.IsNullOrWhiteSpace(prompt))throw new ArgumentException("先写一句想对猫咪说的话吧。");
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(TimeSpan.FromSeconds(125));
            string answer;
            try{
                answer=await Task.Run(()=>Run(prompt,limit.Token),limit.Token).ConfigureAwait(false);
                limit.Token.ThrowIfCancellationRequested();
            }catch(Exception){
                token.ThrowIfCancellationRequested();
                if(limit.IsCancellationRequested)throw new TimeoutException("猫咪等回复超时了，请稍后再试。");
                throw new InvalidOperationException("暂时无法回复，请确认 Codex 已登录且网络正常。");
            }
            if(answer==null)throw new InvalidOperationException("找不到官方 Codex 应用，请检查安装后再试。");
            return answer;
        }
    }
}
