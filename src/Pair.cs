using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net.Security;
using System.Runtime.InteropServices;
partial class Desk {
    string storage=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NeoTerm","phone.dat");
    byte[] paired;
    bool persist;
    // Windows normally dims disabled text. Keep the label legible on the dark panel.
    sealed class PairingCheckBox : CheckBox {
        protected override void OnPaint(PaintEventArgs e) {
            if (Enabled) { base.OnPaint(e); return; }
            var state = Checked
                ? System.Windows.Forms.VisualStyles.CheckBoxState.CheckedDisabled
                : System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedDisabled;
            var size = CheckBoxRenderer.GetGlyphSize(e.Graphics, state);
            var point = new Point(0, (Height - size.Height) / 2);
            CheckBoxRenderer.DrawCheckBox(e.Graphics, point, state);
            int left = size.Width + LogicalToDeviceUnits(4);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left, 0, Width-left, Height),
                ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
    readonly PairingCheckBox remember=new(){Text="Remember this phone", ForeColor=Color.White};
    Button forget=new(){Text="Forget phone"};
    private readonly object gate=new();
    void LoadPair(){
        if(!File.Exists(storage))return;
        var data=ProtectedData.Unprotect(File.ReadAllBytes(storage),null,DataProtectionScope.CurrentUser);
        cert=X509CertificateLoader.LoadPkcs12(data.AsSpan(32),ReadOnlySpan<char>.Empty);
        paired=data[..32];
    }
    void SavePair(byte[] credential){
        var data=ProtectedData.Protect(credential.Concat(cert.Export(X509ContentType.Pfx)).ToArray(),null,DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(storage));
        File.WriteAllBytes(storage+".tmp",data);File.Move(storage+".tmp",storage,true);
        paired=credential;
    }
    bool Authenticate(SslStream s){
        int mode=s.ReadByte();
        if(mode<0||mode>2)return false;
        byte[] key=new byte[mode==2?32:8];s.ReadExactly(key);
        lock(gate){
            if(closing)return false;
            if(mode==2){
                if(paired==null||!CryptographicOperations.FixedTimeEquals(key,paired))return false;
            }else{
                if(paired!=null||!CryptographicOperations.FixedTimeEquals(key,System.Text.Encoding.ASCII.GetBytes(secret)))return false;
                if(mode==1&&persist){
                    SavePair(RandomNumberGenerator.GetBytes(32));
                    s.WriteByte(79);s.Write(paired);
                    return true;
                }
            }
            s.WriteByte(78);return true;
        }
    }
    delegate IntPtr MouseProc(int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll")]static extern IntPtr SetWindowsHookExW(int id,MouseProc proc,IntPtr module,uint thread);
    [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
    [DllImport("kernel32.dll")]static extern IntPtr GetModuleHandleW(IntPtr name);
    MouseProc procMouse;
    IntPtr hook;
    int wheel;
    void StartWheel(){
        wheel=0;
        procMouse=(code,msg,data)=>{
            if(code>=0&&msg==0x20A&&typing&&GetForegroundWindow()==prompt.Handle){
                wheel+=Marshal.ReadInt32(data,8)>>16;
                if(Math.Abs(wheel)>=120){shell.Scroll(wheel/120*3);wheel%=120;wake.Set();}
                return 1;
            }
            return CallNextHookEx(hook,code,msg,data);
        };
        hook=SetWindowsHookExW(14,procMouse,GetModuleHandleW(0),0);
    }
    void StopWheel(){
        if(hook!=0)UnhookWindowsHookEx(hook);
        hook=0;
    }
}
