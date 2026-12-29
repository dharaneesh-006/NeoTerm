using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

partial class Desk:Form {
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,int key);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int code);
    ComboBox ip=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    TextBox folder=new();
    Label status=new(),pin=new();
    Button start=new(){Text="Start"};
    Shell shell=new();
    class FocusForm:Form { protected override bool IsInputKey(Keys key)=>true; }
    Form prompt=new FocusForm();
    IntPtr previous;
    TcpListener listener;
    TcpClient client;
    volatile bool connected,typing,started,closing;
    int probe;
    AutoResetEvent wake=new(false);
    TaskCompletionSource<bool> reply;
    bool busy;
    RSA rsa=RSA.Create(2048);
    X509Certificate2 cert;
    string secret;
    public Desk(string[] args){
        Text="NeoTerm   /   Windows 0.3";ClientSize=new(510,485);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        BackColor=Color.FromArgb(14,21,26);ForeColor=Color.WhiteSmoke;Font=new("Segoe UI",10);
        void add(Control v,int y,int w=454,int h=28,int x=28){
            v.SetBounds(x,y,w,h);Controls.Add(v);
            if(v is Button){v.BackColor=Color.Aquamarine;v.ForeColor=Color.Black;}
        }
        add(new Label{Text=">_  NeoTerm",Font=new("Consolas",21,FontStyle.Bold),ForeColor=Color.Aquamarine},22,430,45);
        add(new Label{Text="Project folder   /   use the same folder as Zed"},77);
        add(folder,105,358);
        folder.Text=ProjectFolder.Restore(args);
        Button browse=new(){Text="Browse"};add(browse,103,88,30,394);
        browse.Click+=(_,_)=>{using FolderBrowserDialog d=new();if(d.ShowDialog()==DialogResult.OK)folder.Text=d.SelectedPath;};
        add(new Label{Text="Laptop address on your phone’s hotspot"},150);
        add(ip,177,278);add(start,175,165,31,317);
        foreach(var net in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up).OrderByDescending(n=>n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))
            foreach(var a in net.GetIPProperties().UnicastAddresses.Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(a.Address)))ip.Items.Add(a.Address);
        if(ip.Items.Count>0)ip.SelectedIndex=0;
        pin.Font=new("Consolas",15,FontStyle.Bold);pin.ForeColor=Color.Aquamarine;
        add(pin,229,460,36);add(status,276,455,66);
        status.Text="Open NeoTerm on your phone and enter the address and code after starting pairing.";
        add(new Label{Text="Ctrl + Alt + T     Switch keyboard / toggle Zed terminal\r\nEsc                     Return to editor",ForeColor=Color.Silver},354,455,60);
        add(remember,418,265,34);add(forget,418,165,34,317);
        forget.Enabled=File.Exists(storage);
        if(forget.Enabled){
            remember.Checked=true;remember.Enabled=false;
            status.Text="Saved phone. Select your project and click Start. Use the IP on your phone, leaving the code blank.";
        }
        forget.Click+=(_,_)=>{
            if(MessageBox.Show("Remove the saved phone and close NeoTerm? Running shell processes will stop.","Forget phone",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            try{lock(gate){File.Delete(storage);closing=true;paired=null;}Close();}
            catch(Exception e){status.Text=e.Message;}
        };
        prompt.FormBorderStyle=FormBorderStyle.None;prompt.ShowInTaskbar=false;prompt.TopMost=true;prompt.StartPosition=FormStartPosition.Manual;
        var area=Screen.PrimaryScreen.WorkingArea;
        prompt.SetBounds(area.Right-320,area.Bottom-54,308,42);
        prompt.BackColor=Color.Aquamarine;
        prompt.Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Text=">_   PHONE INPUT    /    Esc to return",Font=new("Consolas",10,FontStyle.Bold)});
        prompt.KeyPreview=true;
        prompt.KeyPress+=(_,e)=>{if(typing){shell.Send(e.KeyChar==3?67:e.KeyChar<32?e.KeyChar:0,e.KeyChar);wake.Set();}e.Handled=true;};
        prompt.KeyDown+=(_,e)=>{
            int k=e.KeyValue;
            if(e.Control&&(k==38||k==40||k==35)){
                if(k==35)shell.Live();else shell.Scroll(k==38?1:-1);
                wake.Set();e.SuppressKeyPress=true;
            }
            else if(k==27){Release(true);e.SuppressKeyPress=true;}
            else if(k>=33&&k<=40||k==46||k==45||k>=112&&k<=123){
                shell.Send(k,'\0',(uint)((e.Shift?16:0)|(e.Control?8:0)));wake.Set();e.SuppressKeyPress=true;
            }
        };
        prompt.Deactivate+=(_,_)=>Release(false);
        prompt.FormClosing+=(_,e)=>{if(!closing){e.Cancel=true;Release(true);}};
        Shown+=(_,_)=>{if(!RegisterHotKey(Handle,1,0x4003,84)){MessageBox.Show("Ctrl + Alt + T is already registered. Close the other shortcut first.");Close();}};
        start.Click+=(_,_)=>{
            try{
                if(ip.SelectedItem==null||!Directory.Exists(folder.Text))throw new Exception("Check the network and project folder.");
                persist=remember.Checked;
                LoadPair();
                if(paired==null){
                var request=new CertificateRequest("CN=NeoTerm",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
                cert=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddYears(5));
                cert=X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx),null,X509KeyStorageFlags.Exportable);
                secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
                }
                string token=Convert.ToHexString(SHA256.HashData(cert.RawData))[..16]+secret;
                listener=new TcpListener((IPAddress)ip.SelectedItem,48765);listener.Start(2);
                folder.Text=Path.GetFullPath(folder.Text);
                bool savedFolder=ProjectFolder.Save(folder.Text);
                remember.Enabled=false;pin.Text=paired!=null?"Saved phone  /  IP only":string.Join(" ",token.Chunk(4).Select(x=>new string(x)));
                start.Enabled=browse.Enabled=ip.Enabled=folder.Enabled=false;
                status.Text=paired!=null?"Waiting for your saved phone.":"Waiting for phone. Keep this code private.";
                if(!savedFolder)status.Text+=" Could not save the project folder.";
                Task.Run(Serve);
            }catch(Exception e){status.Text=e.Message;}
        };
        FormClosing+=(_,_)=>{closing=true;StopWheel();listener?.Stop();client?.Close();wake.Set();shell.Close();};
    }
    void Release(bool restore){
        if(!typing)return;
        typing=false;StopWheel();prompt.Hide();wake.Set();
        if(restore)SetForegroundWindow(previous);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){if(!busy)Toggle();return;}
        base.WndProc(ref m);
    }
    async void Toggle(){
        if(typing){Release(true);return;}
        busy=true;
        try{
            previous=GetForegroundWindow();
            if(connected){
                var t=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                reply=t;Interlocked.Exchange(ref probe,1);wake.Set();
                await Task.WhenAny(t.Task,Task.Delay(900));
                if(!t.Task.IsCompletedSuccessfully||!t.Task.Result)client?.Close();
                else if(connected&&previous==GetForegroundWindow()){
                    if(!started||shell.child.HasExited){shell.Start(folder.Text);started=true;}
                    typing=true;prompt.Show();StartWheel();prompt.Activate();SetForegroundWindow(prompt.Handle);wake.Set();return;
                }
            }
            GetWindowThreadProcessId(previous,out int pid);
            using var proc=Process.GetProcessById(pid);
            if(!proc.ProcessName.Equals("zed",StringComparison.OrdinalIgnoreCase)){System.Media.SystemSounds.Beep.Play();return;}
            for(int i=0;i<100&&(GetAsyncKeyState(18)<0||GetAsyncKeyState(17)<0||GetAsyncKeyState(84)<0);i++)await Task.Delay(15);
            if(previous==GetForegroundWindow()&&GetAsyncKeyState(18)>=0&&GetAsyncKeyState(17)>=0)SendKeys.SendWait("^"+(char)96);
        }catch(Exception e){status.Text=e.Message;Release(true);}
        finally{busy=false;}
    }
}
