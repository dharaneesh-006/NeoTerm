class Test {
    public static void Run(){
        Shell sh=new();
        string log=Path.Combine(AppContext.BaseDirectory,"test.log");
        try{
            var file = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid()+".txt");
            try {
                string dir = AppContext.BaseDirectory;
                if(!ProjectFolder.Save(dir,file) || ProjectFolder.Restore([],file)!=dir ||
                   ProjectFolder.Restore([Environment.CurrentDirectory],file)!=Environment.CurrentDirectory ||
                   ProjectFolder.Save(file+".missing",file)) throw new Exception("Folder persistence failed");
                File.WriteAllText(file,file+".missing");
                if(ProjectFolder.Restore([],file)!=Environment.CurrentDirectory)throw new Exception("Missing folder fallback failed");
            } finally { File.Delete(file); }
            sh.Start(Environment.CurrentDirectory);
            Thread.Sleep(2200);
            foreach(char c in "echo (31234+41235)\r")sh.Send(c==13?13:0,c);
            byte[] b=new byte[6000];
            for(int k=0;k<20;k++){
                Thread.Sleep(300);
                int n=sh.Frame(b,false,true);
                string result="";
                for(int i=4;i<n-1;i+=271){
                    for(int j=i+1;j<i+271;j+=3)result+=(char)(b[j]+256*b[j+1]);
                    result=result.TrimEnd()+"\n";
                }
                File.WriteAllText(log,result);
                if(result.Contains("72469")){File.AppendAllText(log,"Idle frame bytes "+sh.Frame(b,false,false));break;}
            }
        }catch(Exception e){File.WriteAllText(log,e.ToString());}finally{sh.Close();}
    }
}
class Entry {
    [STAThread] static void Main(string[] args){
        if(args.Contains("--test")){Test.Run();return;}
        ApplicationConfiguration.Initialize();
#if !CHECK
        if(args.Contains("--loopback")){new Desk(args).Loopback();return;}
        if(args.Contains("--connections")){new Desk(args).CheckConnections();return;}
        using var single=new Mutex(true,@"Local\NeoTermDesktop",out bool first);
        using var activate=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\NeoTermRestore");
        if(!first){activate.Set();return;}
        using var desk=new Desk(args);
        var watcher=ThreadPool.RegisterWaitForSingleObject(activate,(_,_)=>desk.RestoreWindow(),null,-1,false);
        try{Application.Run(desk);}finally{watcher.Unregister(null);}
#endif
    }
}
