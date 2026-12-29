package dev.neoterm.display;

import android.app.Activity;
import android.os.Bundle;
import android.graphics.*;
import android.view.*;
import android.widget.*;
import android.content.pm.ActivityInfo;
import java.io.*;
import java.net.*;
import java.security.*;
import java.security.cert.*;
import javax.net.ssl.*;
import java.util.Locale;

public class DisplayActivity extends Activity {
    EditText address,code;
    TextView status;
    Button join,forget;
    CheckBox remember;
    String saved;
    javax.crypto.SecretKey localKey(boolean create)throws Exception{
        KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);
        if(ks.containsAlias("NeoTerm2"))return (javax.crypto.SecretKey)ks.getKey("NeoTerm2",null);
        if(!create)throw new IOException();
        javax.crypto.KeyGenerator gen=javax.crypto.KeyGenerator.getInstance("AES","AndroidKeyStore");
        gen.init(new android.security.keystore.KeyGenParameterSpec.Builder("NeoTerm2",3)
            .setBlockModes("GCM").setEncryptionPaddings("NoPadding").build());
        return gen.generateKey();
    }
    void savePair(String value)throws Exception{
        javax.crypto.Cipher c=javax.crypto.Cipher.getInstance("AES/GCM/NoPadding");
        c.init(1,localKey(true));
        String enc=android.util.Base64.encodeToString(c.getIV(),2)+"."+android.util.Base64.encodeToString(c.doFinal(value.getBytes("US-ASCII")),2);
        if(!getPreferences(0).edit().putString("pair",enc).commit())throw new IOException();
    }
    String loadPair(){
        try{
            String data=getPreferences(0).getString("pair",null);if(data==null)return null;
            int sep=data.indexOf('.');
            javax.crypto.Cipher c=javax.crypto.Cipher.getInstance("AES/GCM/NoPadding");
            c.init(2,localKey(false),new javax.crypto.spec.GCMParameterSpec(128,android.util.Base64.decode(data.substring(0,sep),2)));
            return new String(c.doFinal(android.util.Base64.decode(data.substring(sep+1),2)),"US-ASCII");
        }catch(Exception e){return null;}
    }
    void updatePair(){
        saved=loadPair();forget.setVisibility(saved==null?View.GONE:View.VISIBLE);
        code.setHint(saved==null?"6 groups of 4 characters":"Saved • leave blank to reconnect");
        remember.setEnabled(saved==null);
        if(saved!=null)remember.setChecked(true);
    }
    ScrollView form;
    volatile Socket current;
    volatile int epoch;
    boolean showing;
    final int mint=0xff63ebc0;
    int dp(int n){return (int)(n*getResources().getDisplayMetrics().density);}
    TextView label(LinearLayout root,String text,int size,int color){
        TextView v=new TextView(this);
        v.setText(text); v.setTextColor(color); v.setTextSize(size);
        v.setPadding(0,dp(15),0,dp(6)); root.addView(v);return v;
    }
    EditText input(LinearLayout root,String hint){
        EditText v=new EditText(this);v.setSingleLine();v.setHint(hint);
        v.setTypeface(Typeface.MONOSPACE);v.setInputType(0x91);root.addView(v);return v;
    }
    public void onCreate(Bundle b){
        super.onCreate(b);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        form=new ScrollView(this);form.setBackgroundColor(0xff090f12);
        LinearLayout root=new LinearLayout(this);root.setOrientation(LinearLayout.VERTICAL);
        root.setPadding(dp(26),dp(28),dp(26),dp(28));form.addView(root);
        LinearLayout brand=new LinearLayout(this);brand.setGravity(Gravity.CENTER_VERTICAL);
        ImageView icon=new ImageView(this);icon.setImageDrawable(getApplicationInfo().loadIcon(getPackageManager()));
        brand.addView(icon,dp(54),dp(54));
        label(brand,"  NeoTerm",24,mint).setTypeface(Typeface.DEFAULT_BOLD);
        root.addView(brand);
        label(root,"Pair your laptop",30,-1);
        label(root,"Turn on your hotspot and connect the laptop, or join the same Wi-Fi. Click Start in NeoTerm on Windows.",16,0xffbbc9ce);
        label(root,"Laptop IPv4",14,mint);
        address=input(root,"192.168.43.10");
        address.setText(getPreferences(0).getString("ip",""));
        label(root,"Session code",14,mint);
        code=input(root,"6 groups of 4 characters");
        code.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.AllCaps()});
        remember=new CheckBox(this);remember.setTextColor(Color.WHITE);remember.setText("Remember this laptop");root.addView(remember);
        forget=new Button(this);forget.setText("Forget laptop");root.addView(forget);
        forget.setOnClickListener(v->{if(join.isEnabled()){
            getPreferences(0).edit().remove("pair").apply();code.setText("");updatePair();
            status.setText("Laptop forgotten. Forget the phone on Windows to pair again.");
        }});
        updatePair();
        join=new Button(this);join.setText("Connect display");join.setBackgroundColor(mint);
        join.setTextColor(0xff061513); root.addView(join);
        status=label(root,"Landscape starts when connected. Press Back to disconnect.",15,0xffbbc9ce);
        join.setOnClickListener(v->connect());setContentView(form);
    }
    void stop(String why){
        epoch++;Socket s=current; current=null;
        if(s!=null)new Thread(()->{try{s.close();}catch(Exception ignored){}}).start();
        if(showing){
            showing=false;getWindow().getDecorView().setSystemUiVisibility(0);
            setContentView(form);setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED);
        }
        updatePair();join.setEnabled(true);status.setText(why);
    }
    public void onStop(){super.onStop();if(!join.isEnabled())stop("Paused. Tap Connect to resume.");}
    public void onBackPressed(){if(!join.isEnabled())stop("Disconnected.");else super.onBackPressed();}
    void connect(){
        String host=address.getText().toString().trim();
        String key=code.getText().toString().replaceAll("[- ]","").toUpperCase(Locale.ROOT);
        boolean resume=key.isEmpty()&&saved!=null;
        final String pair=resume?saved:null;
        final boolean want=remember.isChecked();
        final String[] fingerprint=new String[1];
        if(!android.util.Patterns.IP_ADDRESS.matcher(host).matches()||host.contains(":")||host.startsWith("127.")||host.startsWith("0.")||host.startsWith("169.254.")){
            status.setText("Enter the laptop IPv4 address shown in NeoTerm on Windows.");return;
        }
        if(!resume&&!key.matches("[A-F0-9]{24}")){
            status.setText("Enter the 24-character code shown on Windows.");return;
        }
        join.setEnabled(false);status.setText("Connecting… Press Back to cancel.");
        int id=++epoch;
        getPreferences(0).edit().putString("ip",host).apply();
        Screen screen=new Screen();
        new Thread(()->{
            try(Socket raw=new Socket()){
                if(id!=epoch)return;current=raw;
                raw.connect(new InetSocketAddress(host,48765),4500);
                raw.setSoTimeout(18000);raw.setTcpNoDelay(true);
                SSLContext context=SSLContext.getInstance("TLS");
                context.init(null,new TrustManager[]{new X509TrustManager(){
                    public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
                    public void checkClientTrusted(X509Certificate[] chain,String a)throws CertificateException{throw new CertificateException();}
                    public void checkServerTrusted(X509Certificate[] chain,String a)throws CertificateException{
                        try{
                            byte[] hash=MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded());
                            StringBuilder pin=new StringBuilder();
                            for(int i=0;i<32;i++)pin.append(String.format(Locale.ROOT,"%02X",hash[i]));
                            fingerprint[0]=pin.toString();
                            if(resume?!fingerprint[0].equals(pair.substring(0,64)):!fingerprint[0].startsWith(key.substring(0,16)))throw new CertificateException();
                        }catch(Exception e){throw new CertificateException("Check session code",e);}
                    }
                }},null);
                try(SSLSocket s=(SSLSocket)context.getSocketFactory().createSocket(raw,host,48765,true)){
                    s.startHandshake();OutputStream out=s.getOutputStream();
                    out.write(resume?2:want?1:0);
                    if(resume)out.write(android.util.Base64.decode(pair.substring(64),2));
                    else out.write(key.substring(16).getBytes("US-ASCII"));out.flush();
                    DataInputStream in=new DataInputStream(new BufferedInputStream(s.getInputStream()));
                    int answer=in.read();
                    if(answer==79){
                        byte[] token=new byte[32];in.readFully(token);
                        if(!want||resume||epoch!=id)throw new IOException();
                        savePair(fingerprint[0]+android.util.Base64.encodeToString(token,2));
                    }else if(answer!=78)throw new IOException();
                    screen.writer=new android.os.HandlerThread("Scroll");
                    screen.writer.start();
                    screen.handler=new android.os.Handler(screen.writer.getLooper());
                    screen.output=out;
                    runOnUiThread(()->{
                        if(id!=epoch)return;showing=true;
                        if(answer==79)code.setText("");
                        if(!resume&&want&&answer==78)Toast.makeText(this,"Enable Remember on Windows too to save this pairing",Toast.LENGTH_LONG).show();
                        setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE);
                        setContentView(screen);getWindow().getDecorView().setSystemUiVisibility(5894);
                    });
                    byte[] row=new byte[270];
                    while(id==epoch){
                        int type=in.readUnsignedByte();
                        if(type==2){synchronized(out){out.write(2);out.flush();}continue;}
                        if(type!=1)throw new IOException();
                        int x=in.readUnsignedByte(),y=in.readUnsignedByte(),mode=in.readUnsignedByte();
                        for(int r=in.readUnsignedByte();r!=255;r=in.readUnsignedByte()){
                            in.readFully(row);
                            synchronized(screen){
                                for(int i=0;i<90;i++){
                                    screen.txt[r][i]=(char)((row[i*3]&255)|((row[i*3+1]&255)<<8));
                                    screen.col[r][i]=row[i*3+2]&255;
                                }
                            }
                        }
                        synchronized(screen){screen.x=x;screen.y=y;screen.active=(mode&1)!=0;screen.history=(mode&2)!=0;}
                        screen.postInvalidateOnAnimation();
                    }
                }
            }catch(Exception error){
                String message;
                if(error instanceof SSLHandshakeException)message="Laptop identity or code mismatch. Check the address and code before pairing again.";
                else if(error instanceof ConnectException)message="Laptop not listening. Click Start on Windows and confirm the selected IP.";
                else if(error instanceof SocketTimeoutException || error instanceof NoRouteToHostException || error instanceof SocketException)
                    message="Laptop unreachable. Check the hotspot, laptop Wi-Fi address and firewall, then retry.";
                else message="Pairing failed. Check the code. If the saved pair was reset, forget it on both devices.";
                runOnUiThread(()->{if(id==epoch)stop(showing?"Disconnected. Rejoin the same network, check the IP and tap Connect.":message);});
            }
            finally{if(screen.writer!=null)screen.writer.quit();}
        }).start();
    }
    class Screen extends View{
        char[][] txt=new char[21][90];int[][] col=new int[21][90];
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        int x,y;boolean active,history;
        android.os.HandlerThread writer;
        android.os.Handler handler;
        OutputStream output;
        float lastY;
        void send(int n){
            if(handler==null)return;
            handler.post(()->{try{synchronized(output){output.write(n);output.flush();}}catch(IOException ignored){}});
        }
        public boolean onTouchEvent(MotionEvent e){
            if(e.getActionMasked()==MotionEvent.ACTION_DOWN){
                lastY=e.getY();
                if(lastY>getHeight()*21/22.5f)send(3);
            }else if(e.getActionMasked()==MotionEvent.ACTION_MOVE){
                float step=getHeight()/22.5f;
                int rows=(int)((e.getY()-lastY)/step);
                if(rows!=0){lastY+=rows*step;send(128+Math.max(-45,Math.min(45,rows)));}
            }
            return true;
        }
        public boolean onGenericMotionEvent(MotionEvent e){
            if(e.getAction()==MotionEvent.ACTION_SCROLL){
                send(128+Math.max(-45,Math.min(45,Math.round(3*e.getAxisValue(MotionEvent.AXIS_VSCROLL)))));return true;
            }
            return super.onGenericMotionEvent(e);
        }
        int[] pal={0xff000000,0xff628afa,0xff41bb87,0xff57bccc,0xffef6868,0xffc586dc,0xffe5ba68,0xffdbe3e8,0xff788793,0xff42a9ff,0xff98c379,0xff80efff,0xffd16971,0xffffafff,0xffffdd86,-1};
        Screen(){super(DisplayActivity.this);p.setTypeface(Typeface.MONOSPACE);setBackgroundColor(Color.BLACK);}
        protected synchronized void onDraw(Canvas c){
            float h=getHeight()/22.5f,w=(getWidth()-dp(18))/90f;
            p.setTextSize(Math.min(h*.81f,w/0.61f));w=p.measureText("M");
            float left=(getWidth()-90*w)/2;
            for(int r=0;r<21;r++){
                for(int i=0,j;i<90;i=j){
                    int a=col[r][i];j=i+1;while(j<90&&col[r][j]==a)j++;
                    if(a>15){p.setColor(pal[a>>4]);c.drawRect(left+w*i,r*h,left+w*j,(r+1)*h,p);}
                    p.setColor(pal[a&15]);c.drawText(txt[r],i,j-i,left+w*i,(r+.8f)*h,p);
                }
            }
            p.setColor(active?mint:0xff899da5);
            c.drawText(history?"↑  HISTORY     Tap here to return to live output":active?"●  POWERSHELL     Ctrl + Alt + T   return to editor":"○  MONITOR     Ctrl + Alt + T   type here",left,22*h,p);
            if(active&&!history)c.drawRect(left+x*w,(y+.88f)*h,left+(x+1)*w,(y+1)*h,p);
        }
    }
}
