using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
partial class Desk {
 public void Loopback(){
    string path=Path.Combine(AppContext.BaseDirectory,"link.log");
    storage=Path.Combine(AppContext.BaseDirectory,Guid.NewGuid()+".tmp");
    File.WriteAllText(path,"");
    void Log(string msg)=>File.AppendAllText(path,msg+Environment.NewLine);
    try{
        _=Handle;
        cert=new CertificateRequest("CN=NeoTerm",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddDays(1));
        cert=X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx),null,X509KeyStorageFlags.Exportable);
        secret="AB234567";persist=true;
        listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        Task.Run(Serve);
        var original=cert.RawData;
        SslStream Connect(byte mode,byte[] auth){
            var tcp=new TcpClient();tcp.Connect((IPEndPoint)listener.LocalEndpoint);tcp.ReceiveTimeout=4500;
            var ssl=new SslStream(tcp.GetStream(),false,(_,remote,_,_)=>remote.GetRawCertData().SequenceEqual(original));
            ssl.AuthenticateAsClient("NeoTerm");
            ssl.WriteByte(mode);ssl.Write(auth);return ssl;
        }
        byte[] token=new byte[32];
        using(var first=Connect(1,"AB234567"u8.ToArray())){
            if(first.ReadByte()!=79)throw new Exception("No credential");
            first.ReadExactly(token);
            if(first.ReadByte()!=2)throw new Exception("missing ping");
            first.WriteByte(2);
        }
        Log("First pairing received a credential");
        if(!SpinWait.SpinUntil(()=>!connected,3000))throw new Exception("disconnect");
        paired=null;cert=null;LoadPair();
        if(!token.SequenceEqual(paired))throw new Exception("saved token");
        Log("Windows credential reloaded");
        using(var bad=Connect(2,new byte[32])){
            if(bad.ReadByte()!=-1)throw new Exception("wrong credential accepted");
        }
        Log("Rejected wrong phone");
        using var ssl=Connect(2,token);
        if(ssl.ReadByte()!=78||ssl.ReadByte()!=2)throw new Exception("reconnect failed");
        ssl.WriteByte(2);
        Log("Saved reconnect succeeded");
        shell.Start(Environment.CurrentDirectory);
        Thread.Sleep(1700);
        foreach(char c in "1..65 | ForEach-Object { echo LINE-$_ }\r")shell.Send(c==13?13:0,c);
        Thread.Sleep(1100);
        started=true;wake.Set();
        string[] rows=new string[21];
        string Frame(bool history){
            int type=ssl.ReadByte();
            while(type==2){ssl.WriteByte(2);type=ssl.ReadByte();}
            if(type!=1)throw new Exception("bad frame");
            ssl.ReadByte();ssl.ReadByte();
            if(((ssl.ReadByte()&2)!=0)!=history)throw new Exception("history flag");
            byte[] row=new byte[270];
            for(int r=ssl.ReadByte();r!=255;r=ssl.ReadByte()){
                ssl.ReadExactly(row);string text="";
                for(int j=0;j<270;j+=3)text+=(char)(row[j]+256*row[j+1]);
                rows[r]=text.Trim();
            }
            return string.Join(" ",rows);
        }
        string bottom=Frame(false);
        if(!bottom.Contains("LINE-65"))throw new Exception(bottom);
        ssl.WriteByte(158);
        string earlier=Frame(true);
        if(!earlier.Contains("LINE-30")||earlier.Contains("LINE-65"))throw new Exception(earlier);
        shell.Scroll(1);wake.Set();
        if(Frame(true)==earlier)throw new Exception("keyboard up");
        shell.Scroll(-1);wake.Set();
        if(Frame(true)!=earlier)throw new Exception("keyboard down");
        ssl.WriteByte(3);
        if(Frame(false)!=bottom)throw new Exception("live mismatch");
        Log("65-line console, remote scroll, local scroll both ways and return to live passed");
    }catch(Exception e){Log(e.ToString());}
    finally{closing=true;listener?.Stop();client?.Close();shell.Close();File.Delete(storage);}
 }
}
