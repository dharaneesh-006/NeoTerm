using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
partial class Desk {
    async Task Serve(){
        while(!closing&&!stopping){
            try{
                using var c=await listener.AcceptTcpClientAsync().ConfigureAwait(false);client=c;if(stopping||closing)return;
                c.NoDelay=true;c.ReceiveTimeout=4500;c.SendTimeout=3000;
                using var s=new SslStream(c.GetStream());
                s.AuthenticateAsServer(cert);
                if(!Authenticate(s)){Thread.Sleep(750);continue;}
                c.ReceiveTimeout=0;
                shell.Live();
                connected=true;
                Post(()=>{if(stopping||!connected)return;SetState("CONNECTED",Color.Aquamarine);if(paired!=null){forget.Enabled=true;pin.Text="Saved phone  /  IP only";}
                status.Text="Connected. Use Ctrl + Alt + T in Zed to start PowerShell.";WindowState=FormWindowState.Minimized;});
                byte[] b=new byte[6000];bool first=true;
                long ping=0,deadline=0;int delay=25;
                byte[] commands=new byte[64];
                Task<int> Receive(){
                    var task=s.ReadAsync(commands.AsMemory()).AsTask();
                    _=task.ContinueWith(t=>{_=t.Exception;wake.Set();},TaskScheduler.Default); return task;
                }
                var incoming=Receive();
                bool requested=false;
                while(!closing&&!stopping){
                    if(incoming.IsCompleted){
                        int count=incoming.GetAwaiter().GetResult();
                        if(count==0)break;
                        for(int i=0;i<count;i++){
                            int cmd=commands[i];
                            if(cmd==2&&deadline!=0){
                                deadline=0;
                                if(requested)reply?.TrySetResult(true);
                            }else if(cmd==3)shell.Live();
                            else if(cmd>=83&&cmd<=173)shell.Scroll(cmd-128);
                        }
                        incoming=Receive();
                    }
                    long now=Environment.TickCount64;
                    if(deadline!=0&&now>=deadline)break;
                    if(deadline==0&&(Volatile.Read(ref probe)!=0||now>=ping)){
                        requested=Interlocked.Exchange(ref probe,0)!=0;
                        s.WriteByte(2);deadline=now+1800;ping=now+8000;
                    }
                    if(started){
                        int n=shell.Frame(b,typing,first);
                        if(n>0){s.Write(b,0,n);first=false;delay=32;}
                        else delay=Math.Min(450,delay*2);
                    }else delay=500;
                    if(wake.WaitOne(delay))delay=25;
                }
            }catch(Exception e) when(!closing){if(Environment.GetCommandLineArgs().Contains("--loopback"))File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"server.log"),e.ToString());}
            catch(Exception){return;}
            finally{
                connected=false;probe=0;reply?.TrySetResult(false);
                if(!closing&&!stopping)Post(()=>{if(stopping||bound==null||connected)return;Release(true);SetState("WAITING",Color.LightSkyBlue);status.Text=paired!=null?"Waiting for your saved phone. Enter IP only.":"Waiting for phone. Reconnect using the same code.";});
            }
        }
    }
}
