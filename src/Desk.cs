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
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        StartPosition=FormStartPosition.CenterScreen;
        Text="NeoTerm";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize=new(540,538);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        BackColor=Color.FromArgb(7,19,29);ForeColor=Color.WhiteSmoke;Font=new("Segoe UI",10);
        var muted=Color.FromArgb(174,194,209);
        void add(Control v,int y,int w=480,int h=28,int x=30){
            v.SetBounds(x,y,w,h);Controls.Add(v);
            if(v is Button btn){
                btn.FlatStyle=FlatStyle.Flat;btn.FlatAppearance.BorderSize=0;btn.Cursor=Cursors.Hand;
                btn.BackColor=Color.FromArgb(27,48,63);btn.ForeColor=Color.WhiteSmoke;
                if(btn==start){btn.BackColor=Color.Aquamarine;btn.ForeColor=BackColor;btn.Font=new Font(Font,FontStyle.Bold);}
            }
            if(v is Label lbl)lbl.UseMnemonic=false;
        }
        add(new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},22,50,50);
        add(new Label{Text="NeoTerm",Font=new("Segoe UI",19,FontStyle.Bold)},27,210,45,86);
        state.Font=new Font("Consolas",11,FontStyle.Bold);add(state,32,195,30,315);
        add(new Label{Text="Project folder",ForeColor=muted},89);
        add(folder,115,367);add(browse,111,104,34,406);
        folder.Text=ProjectFolder.Restore(args);
        browse.Click+=(_,_)=>{using FolderBrowserDialog d=new(){InitialDirectory=folder.Text};if(d.ShowDialog()==DialogResult.OK)folder.Text=d.SelectedPath;};
        add(new Label{Text="Laptop IPv4 address",ForeColor=muted},163);
        add(ip,190,367);add(refresh,186,104,34,406);
        add(remember,227,257,34);add(wifi,227,151,34,359);
        add(start,275,480,42);
        pin.Font=new("Consolas",15,FontStyle.Bold);pin.ForeColor=Color.Aquamarine;
        pin.TextAlign=ContentAlignment.MiddleCenter;add(pin,327,480,34);
        add(status,371,480,68);
        add(new Label{Text="Ctrl + Alt + T    Switch terminal\r\nEsc                    Return to editor",ForeColor=muted},458,305,55);
        add(forget,461,151,36,359);
        forget.Enabled=File.Exists(storage);
        if(forget.Enabled){remember.Checked=true;remember.Enabled=false;}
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
        Shown+=(_,_)=>{
            if(!RegisterHotKey(Handle,1,0x4003,84)){
                MessageBox.Show("Ctrl + Alt + T is already in use. Check the NeoTerm tray icon or close the application using this shortcut.","NeoTerm");Close();return;
            }
            Watch();
        };
        start.Click+=(_,_)=>Listen();
        FormClosing+=(_,e)=>{
            if(!closing&&started&&shell.child!=null&&!shell.child.HasExited&&e.CloseReason==CloseReason.UserClosing&&
               MessageBox.Show("Exit NeoTerm and end the running PowerShell session? Minimize instead to keep it open.","NeoTerm",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                e.Cancel=true;return;
            }
            closing=true;Unwatch();StopWheel();listener?.Stop();client?.Close();wake.Set();shell.Close();
        };
    }
    internal void RestoreWindow()=>Post(ShowDesk);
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
