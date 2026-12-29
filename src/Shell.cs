using System.Diagnostics;
using System.Runtime.InteropServices;
using static System.Runtime.InteropServices.Marshal;

class Shell {
    const string K="kernel32.dll";
    [StructLayout(LayoutKind.Sequential)] struct Coord(short x,short y){public short X=x,Y=y;}
    [StructLayout(LayoutKind.Sequential)] struct Rect{public short L,T,R,B;}
    [StructLayout(LayoutKind.Sequential)] struct Info{public Coord Size,Cursor;public ushort Attr;public Rect Window;public Coord Max;}
    [StructLayout(LayoutKind.Sequential)] struct Key{public int Type,Down;public ushort Repeat,Code,Scan,Char;public uint State;}
    [DllImport(K)]static extern bool AllocConsole();
    [DllImport(K)]static extern IntPtr GetConsoleWindow();
    [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int n);
    [DllImport(K)]static extern IntPtr GetStdHandle(int n);
    [DllImport(K)]static extern bool GetConsoleScreenBufferInfo(IntPtr h,out Info i);
    [DllImport(K)]static extern bool SetConsoleWindowInfo(IntPtr h,bool abs,ref Rect r);
    [DllImport(K)]static extern bool SetConsoleScreenBufferSize(IntPtr h,Coord size);
    [DllImport(K)]static extern bool ReadConsoleOutputW(IntPtr h,[Out]int[] cells,Coord size,Coord origin,ref Rect r);
    [DllImport(K)]static extern bool WriteConsoleInputW(IntPtr h,Key[] k,int n,out int count);
    [DllImport(K)]static extern bool GenerateConsoleCtrlEvent(int type,int group);
    [DllImport(K)]static extern bool SetConsoleCtrlHandler(Handler callback,bool add);
    delegate bool Handler(uint type);
    static Handler handler=t=>t==0;
    IntPtr input,output;
    public Process child;
    public void Start(string dir){
        if(output==0){
            if(!AllocConsole())throw new Exception("Could not allocate console.");
            ShowWindow(GetConsoleWindow(),0);SetConsoleCtrlHandler(handler,true);
            input=GetStdHandle(-10);output=GetStdHandle(-11);
            Rect small=new(){R=79,B=19};
            SetConsoleWindowInfo(output,true,ref small);
            if(!SetConsoleScreenBufferSize(output,new(90,500)))throw new Exception("Could not set console width.");
            Rect view=new(){R=89,B=20};SetConsoleWindowInfo(output,true,ref view);
        }
        using var script = new StreamReader(typeof(Shell).Assembly.GetManifestResourceStream("NeoTerm.Prompt.ps1"));
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            WorkingDirectory = dir,
            UseShellExecute = false
        };
        start.Environment["NEOTERM_HOME"] = AppContext.BaseDirectory;
        foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NoExit", "-Command", script.ReadToEnd() })
            start.ArgumentList.Add(arg);
        child = Process.Start(start);
    }
    public void Send(int vk,char c,uint mods=0){
        Live();if(c==3){GenerateConsoleCtrlEvent(0,0);return;}
        Key k=new(){Type=1,Down=1,Repeat=1,Code=(ushort)vk,Char=c,State=mods};
        Key up=k;up.Down=0;WriteConsoleInputW(input,[k,up],2,out _);
    }
    int[] cells=new int[1890],old=new int[1890];
    int last=-1,anchor=-1,latest;
    readonly object scrollGate=new();
    public void Live(){lock(scrollGate)anchor=-1;}
    public void Scroll(int rows){
        lock(scrollGate){
            int pos=Math.Clamp((anchor<0?latest:anchor)-rows,0,latest);
            anchor=pos==latest?-1:pos;
        }
    }
    public int Frame(byte[] buf,bool typing,bool force){
        if(!GetConsoleScreenBufferInfo(output,out var i))return 0;
        int top=Math.Max(0,Math.Max(i.Window.T,i.Cursor.Y-20));
        bool history;
        lock(scrollGate){
            latest=top;
            if(anchor>=latest)anchor=-1;
            history=anchor>=0;
            if(history)top=anchor;
        }
        Rect rect=new(){T=(short)top,B=(short)(top+20),R=89};
        if(!ReadConsoleOutputW(output,cells,new(90,21),new(0,0),ref rect))return 0;
        int sig=history?(typing?200000:200001):i.Cursor.X+256*(i.Cursor.Y-top)+(typing?65536:0);
        int n=0;buf[n++]=1;buf[n++]=(byte)i.Cursor.X;buf[n++]=(byte)(i.Cursor.Y-top);buf[n++]=(byte)((typing?1:0)|(history?2:0));
        for(int r=0;r<21;r++){
            if(!force&&cells.AsSpan(r*90,90).SequenceEqual(old.AsSpan(r*90,90)))continue;
            buf[n++]=(byte)r;
            for(int k=r*90;k<(r+1)*90;k++){
                int a=cells[k];buf[n++]=(byte)a;buf[n++]=(byte)(a>>8);buf[n++]=(byte)(a>>16);
            }
        }
        if(!force&&last==sig&&n==4)return 0;
        (old,cells)=(cells,old);last=sig;buf[n++]=255;return n;
    }
    public void Close(){if(child!=null&&!child.HasExited)child.Kill(true);}
}
