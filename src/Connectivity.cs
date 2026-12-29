using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Diagnostics;
using System.Security.Cryptography;

partial class Desk {
    internal record Link(string Adapter, string Name, IPAddress Address, bool Wireless) {
        public override string ToString() => $"{Address}    /    {Name}";
    }
    internal static bool Usable(IPAddress address) {
        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) return false;
        var b = address.GetAddressBytes();
        return b[0] > 0 && b[0] < 224 && !(b[0] == 169 && b[1] == 254);
    }
    internal static Link[] Links() {
        try {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                    n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet &&
                    !new[]{"Virtual","VMware","Hyper-V","TAP-Windows","VirtualBox","VPN","WSL"}.Any(
                        v => n.Description.Contains(v,StringComparison.OrdinalIgnoreCase) || n.Name.Contains(v,StringComparison.OrdinalIgnoreCase)))
                .SelectMany(n => n.GetIPProperties().UnicastAddresses
                    .Where(a => Usable(a.Address) && a.DuplicateAddressDetectionState == DuplicateAddressDetectionState.Preferred)
                    .Select(a => new Link(n.Id,n.Name,a.Address,n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)))
                .OrderByDescending(l=>l.Wireless).ToArray();
        } catch(NetworkInformationException) {return [];}
    }
    Func<Link[]> getLinks = Links;
    string preferencesFile;
    readonly Button browse = new(){Text="Browse"};
    readonly Button refresh = new(){Text="Refresh"};
    readonly Button wifi = new(){Text="Wi-Fi settings"};
    readonly Label state = new(){TextAlign=ContentAlignment.MiddleRight};
    readonly NotifyIcon tray=new();
    readonly System.Windows.Forms.Timer debounce = new(){Interval=850};
    Task service;
    Link bound;
    volatile bool stopping;
    void SetState(string text,Color color){
        state.Text=text;
        state.ForeColor=color;
        tray.Text="NeoTerm  /  "+text;
    }
    void Post(Action callback) {
        if(!closing && IsHandleCreated)try{BeginInvoke(()=>{if(!closing)callback();});}catch(InvalidOperationException){}
    }
    void ScheduleRefresh(object sender,EventArgs args) => Post(()=>{debounce.Stop();debounce.Start();});
    void ShowDesk() {
        Show();WindowState=FormWindowState.Normal;Activate();
    }
    void Watch(){
        debounce.Tick+=(_,_)=>{debounce.Stop();RefreshLinks();};
        refresh.Click+=(_,_)=>RefreshLinks();
        wifi.Click+=(_,_)=>{
            try{Process.Start(new ProcessStartInfo("ms-settings:network-wifi"){UseShellExecute=true});}
            catch{status.Text="Open Windows Settings > Network & internet > Wi-Fi.";}
        };
        NetworkChange.NetworkAddressChanged+=ScheduleRefresh;
        NetworkChange.NetworkAvailabilityChanged+=ScheduleRefresh;
        tray.Icon=Icon;
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Open NeoTerm",null,(_,_)=>ShowDesk());
        tray.ContextMenuStrip.Items.Add("Exit NeoTerm",null,(_,_)=>Close());
        tray.DoubleClick+=(_,_)=>ShowDesk();
        tray.Visible=true;
        Resize+=(_,_)=>{if(WindowState==FormWindowState.Minimized && tray.Visible)Hide();};
        RefreshLinks();
    }
    void Unwatch(){
        NetworkChange.NetworkAddressChanged-=ScheduleRefresh;
        NetworkChange.NetworkAvailabilityChanged-=ScheduleRefresh;
        debounce.Dispose();
        tray.Visible=false;tray.Dispose();
    }
    void RefreshLinks(){
        if(stopping||closing)return;
        var available=getLinks();
        if(bound!=null){
            if(!available.Contains(bound))StopListening(true);
            return;
        }
        var prior=ip.SelectedItem as Link;
        ip.Items.Clear();ip.Items.AddRange(available);
        if(available.Length>0)ip.SelectedItem=available.FirstOrDefault(l=>l==prior)??available[0];
        start.Enabled=ip.Enabled=available.Length>0;
        bool wireless=available.Any(l=>l.Wireless);
        SetState(wireless?"READY":available.Length>0?"LAN ONLY":"OFFLINE",wireless?Color.Aquamarine:Color.FromArgb(255,221,134));
        status.Text=available.Length==0?
            "Turn on your phone’s hotspot and join it in Wi-Fi settings. Zed’s local terminal is still available.":
            !wireless?"No Wi-Fi connection. Join your phone’s hotspot, or select a wired address reachable from your phone.":
            File.Exists(storage)?"Saved phone. Confirm both devices share a network, then click Start. Leave the phone’s code field blank.":
            "Join your phone’s hotspot, choose the matching laptop address and click Start to pair.";
    }
    void StopListening(bool lost){
        if(stopping||closing||bound==null)return;
        stopping=true;connected=false;Release(true);start.Enabled=false;
        SetState("STOPPING",Color.Silver);
        listener?.Stop();client?.Close();wake.Set();
        if(service==null||service.IsCompleted)FinishStop(lost);
        else _=service.ContinueWith(_=>Post(()=>FinishStop(lost)),TaskScheduler.Default);
    }
    void FinishStop(bool lost){
        if(closing)return;
        listener=null;client=null;bound=null;stopping=false;
        pin.Text="";start.Text="Start";browse.Enabled=folder.Enabled=!started||shell.child.HasExited;
        remember.Enabled=!File.Exists(storage);forget.Enabled=File.Exists(storage);
        RefreshLinks();
        if(lost){
            status.Text="Network changed. Join the hotspot, check the new address and click Start. PowerShell stays open.";
            if(!Visible && tray.Visible)tray.ShowBalloonTip(4000,"NeoTerm paused","Reconnect to your hotspot and reopen NeoTerm from the tray.",ToolTipIcon.Info);
        }else if(started)status.Text="Display paused. Click Start to reconnect to your running shell.";
    }
    void Listen(){
        if(bound!=null){StopListening(false);return;}
        try{
            if(ip.SelectedItem is not Link selected || !getLinks().Contains(selected)){RefreshLinks();return;}
            if(!Directory.Exists(folder.Text)){status.Text="Choose an existing project folder before starting.";return;}
            persist=remember.Checked;
            if(cert==null){
                LoadPair();
                if(paired==null){
                    var request=new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=NeoTerm",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
                    using var original=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddYears(5));
                    cert=System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(original.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx),null,System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.Exportable);
                }
            }
            secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
            var code=Convert.ToHexString(SHA256.HashData(cert.RawData))[..16]+secret;
            folder.Text=Path.GetFullPath(folder.Text);
            listener=new TcpListener(selected.Address,48765);listener.Start(2);
            bound=selected;
            remember.Enabled=browse.Enabled=ip.Enabled=folder.Enabled=false;
            pin.Text=paired!=null?"Saved phone  /  IP only":string.Join(" ",code.Chunk(4).Select(x=>new string(x)));
            start.Text="Stop";SetState("WAITING",Color.FromArgb(111,194,255));
            status.Text=paired!=null?"Open NeoTerm on the saved phone. Check the IP and tap Connect.":"Enter the IP and code on the phone. Keep this code private.";
            if(!ProjectFolder.Save(folder.Text,preferencesFile))status.Text+=" Folder preference was not saved.";
            service=Task.Run(Serve);
        }catch(SocketException e){
            listener?.Stop();RefreshLinks();
            status.Text=e.SocketErrorCode==SocketError.AddressAlreadyInUse?"Port 48765 is in use. Close the other listener and retry.":"Could not listen on this address. Reconnect and refresh the network list.";
        }catch(CryptographicException){status.Text="Windows could not read pairing data. Forget the saved phone and pair again.";}
        catch(Exception e){status.Text=e.Message;}
    }
}
