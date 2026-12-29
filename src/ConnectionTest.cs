using System.Net;

partial class Desk
{
    // Simulate adapter changes without modifying the user's real network.
    internal void CheckConnections()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "connections.log");
        File.WriteAllText(path, "");
        void Check(bool value, string label)
        {
            if (!value) throw new Exception(label);
            File.AppendAllText(path, "PASS " + label + Environment.NewLine);
        }
        try
        {
            _ = Handle;
            bool enabledBefore = remember.Enabled;
            foreach (bool enabled in new[]{true,false}) {
                remember.Enabled = enabled;
                using var image = new Bitmap(remember.Width, remember.Height);
                remember.DrawToBitmap(image, remember.ClientRectangle);
                int white = 0;
                for (int x = remember.Width/5; x < image.Width; x++)
                    for (int y = 0; y < image.Height; y++)
                        if (image.GetPixel(x,y).ToArgb() == Color.White.ToArgb()) white++;
                Check(white > 5, "white pairing text, enabled=" + enabled);
            }
            remember.Enabled = enabledBefore;
            Check(!Usable(IPAddress.Loopback) && !Usable(IPAddress.IPv6Loopback) &&
                !Usable(IPAddress.Parse("169.254.9.2")) && !Usable(IPAddress.Any) &&
                Usable(IPAddress.Parse("192.168.43.12")), "IPv4 filtering");
            Link[] simulated = [];
            getLinks = () => simulated;
            RefreshLinks();
            Check(!start.Enabled && state.Text == "OFFLINE", "offline launch");
            var lan = new Link("ethernet", "Ethernet", IPAddress.Parse("192.168.0.12"), false);
            var wifiLink = new Link("wifi", "Wi-Fi", IPAddress.Loopback, true);
            simulated = [lan];
            RefreshLinks();
            Check(start.Enabled && state.Text == "LAN ONLY", "wired only");
            simulated = [wifiLink];
            RefreshLinks();
            Check(start.Enabled && state.Text == "READY", "hotspot available");
            folder.Text = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString());
            Listen();
            Check(bound == null && status.Text.StartsWith("Choose"), "missing project");
            folder.Text = Environment.CurrentDirectory;
            storage = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid()+".dat");
            preferencesFile = storage+".txt";
            using (var held = new System.Net.Sockets.TcpListener(IPAddress.Loopback,48765))
            {
                held.ExclusiveAddressUse=true;
                held.Start();
                Listen();
                Check(bound == null && start.Enabled, "port conflict permits retry");
            }
            Listen();
            Check(bound != null && start.Text=="Stop", "start listening");
            simulated = [wifiLink with {Address=IPAddress.Parse("192.168.20.35")}];
            RefreshLinks();
            void WaitForStop()
            {
                long timeout=Environment.TickCount64+4000;
                while(stopping && Environment.TickCount64<timeout) {Application.DoEvents();Thread.Sleep(10);}
            }
            WaitForStop();
            Check(!stopping && bound==null && start.Enabled && !connected, "changed address releases listener");
            simulated=[wifiLink];RefreshLinks();Listen();
            Check(bound!=null,"restart after network change");
            simulated=[];RefreshLinks();WaitForStop();
            Check(!stopping && bound==null && !start.Enabled && !connected && state.Text=="OFFLINE",$"loss of all adapters (state={state.Text}, stopping={stopping}, enabled={start.Enabled}, connected={connected})");
            File.AppendAllText(path,"Complete");
        }
        catch(Exception e){File.AppendAllText(path,"FAIL "+e); Environment.ExitCode=1;}
        finally
        {
            closing=true;listener?.Stop();client?.Close();wake.Set();
            if(preferencesFile!=null)File.Delete(preferencesFile);
        }
    }
}
