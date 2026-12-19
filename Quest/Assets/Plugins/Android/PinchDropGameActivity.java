package com.pinchdrop.quest;

import ai.onnxruntime.*;
import java.nio.FloatBuffer;
import java.util.Collections;
import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.util.Log;

import com.unity3d.player.UnityPlayer;
import com.unity3d.player.UnityPlayerGameActivity;

import java.io.ByteArrayOutputStream;
import java.io.*;
import java.net.*;
import java.util.concurrent.atomic.*;

/**
 * Unity GameActivity entry point with a Storage Access Framework image picker.
 * ACTION_OPEN_DOCUMENT grants this app access to the selected image without requesting broad
 * READ_MEDIA_IMAGES storage permission on Quest/Android 14.
 */
public class PinchDropGameActivity extends UnityPlayerGameActivity {
    private static final String TAG = "PinchDropGallery";
    private static final int PICK_IMAGE_REQUEST = 0x5044;
    private static final int MAX_IMAGE_BYTES = 64 * 1024 * 1024;

    private String callbackObject = "PinchDropBootstrap";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
    }

    @Override
    public boolean dispatchKeyEvent(android.view.KeyEvent event) {
        String key = null;
        switch (event.getKeyCode()) {
            case android.view.KeyEvent.KEYCODE_N: key = "next"; break;
            case android.view.KeyEvent.KEYCODE_P: key = "previous"; break;
            case android.view.KeyEvent.KEYCODE_EQUALS: key = "plus"; break;
            case android.view.KeyEvent.KEYCODE_MINUS: key = "minus"; break;
            case android.view.KeyEvent.KEYCODE_0: key = "reset"; break;
        }
        if (key != null) {
            if (event.getAction() == android.view.KeyEvent.ACTION_UP)
                UnityPlayer.UnitySendMessage(callbackObject, "PhotoShortcut", key);
            return true;
        }
        if (event.getKeyCode() == android.view.KeyEvent.KEYCODE_D) {
            if (event.getAction() == android.view.KeyEvent.ACTION_UP)
                UnityPlayer.UnitySendMessage(callbackObject, "PreviewSample", "");
            return true;
        }
        if (event.getKeyCode() == android.view.KeyEvent.KEYCODE_G) {
            if (event.getAction() == android.view.KeyEvent.ACTION_UP)
                UnityPlayer.UnitySendMessage("PinchDrop Glass UI", "ChooseFromKeyboard", "");
            return true;
        }
        return super.dispatchKeyEvent(event);
    }

    private volatile float[] prediction;
    private volatile int inferenceState;
    public int depthStatus() { return inferenceState; }
    public float[] takeDepth() {
        float[] result = prediction;
        prediction = null;
        inferenceState = 0;
        return result;
    }

    // A single worker owns all native resources. Release them once the static photo is processed.
    public synchronized void predictDepth(float[] pixels, int width, int height, boolean fill) {
        if (inferenceState == 1) throw new IllegalStateException("Depth inference busy");
        inferenceState = 1;
        new Thread(() -> {
            long started = android.os.SystemClock.elapsedRealtime();
            try (InputStream stream = getAssets().open(fill ? "migan.onnx" : "depth-v2.onnx");
                 ByteArrayOutputStream model = new ByteArrayOutputStream(30000000);
                 OrtSession.SessionOptions options = new OrtSession.SessionOptions()) {
                byte[] block = new byte[65536];
                int n;
                while ((n = stream.read(block)) != -1) model.write(block, 0, n);
                options.setIntraOpNumThreads(3);
                options.setInterOpNumThreads(1);
                OrtEnvironment env = OrtEnvironment.getEnvironment();
                try (OrtSession session = env.createSession(model.toByteArray(), options);
                     OnnxTensor tensor = fill ? unsignedTensor(env,pixels,0,3,width,height)
                        : OnnxTensor.createTensor(env,FloatBuffer.wrap(pixels),new long[]{1,3,height,width});
                     OnnxTensor mask = fill ? unsignedTensor(env,pixels,3*width*height,1,width,height) : null) {
                    java.util.Map<String,OnnxTensor> inputs = new java.util.HashMap<>();
                    inputs.put(fill ? "image" : session.getInputNames().iterator().next(),tensor);
                    if (fill) inputs.put("mask",mask);
                    try (OrtSession.Result output = session.run(inputs)) {
                        OnnxTensor result = (OnnxTensor)output.get(0);
                        float[] map = new float[width * height * (fill ? 3 : 1)];
                        if (fill) {
                            java.nio.ByteBuffer bytes = result.getByteBuffer();
                            if (bytes.remaining()!=map.length) throw new IllegalStateException("MI-GAN output shape");
                            for (int i=0;i<map.length;i++) map[i]=bytes.get() & 255;
                        } else result.getFloatBuffer().get(map);
                        prediction = map;
                    }
                }
                Log.i(TAG, (fill ? "MI-GAN " : "Depth Anything V2 ") + width + "x" + height + " in " +
                    (android.os.SystemClock.elapsedRealtime() - started) + " ms");
                inferenceState = 2;
            } catch (Exception | LinkageError failure) {
                Log.e(TAG, "Depth inference failed", failure);
                inferenceState = -1;
            }
        }, "PhotoDepth").start();
    }

    private static OnnxTensor unsignedTensor(OrtEnvironment env,float[] data,int start,
            int channels,int w,int h) throws OrtException {
        java.nio.ByteBuffer buffer = java.nio.ByteBuffer.allocateDirect(channels*w*h);
        for (int i=0;i<buffer.capacity();i++) buffer.put((byte)data[start+i]);
        buffer.flip();
        return OnnxTensor.createTensor(env,buffer,new long[]{1,channels,h,w},OnnxJavaType.UINT8);
    }

    public void openGalleryImagePicker(String unityObjectName) {
        if (unityObjectName != null && !unityObjectName.isEmpty()) {
            callbackObject = unityObjectName;
        }

        runOnUiThread(() -> {
            try {
                Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT);
                intent.addCategory(Intent.CATEGORY_OPENABLE);
                intent.setType("image/*");
                intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                startActivityForResult(intent, PICK_IMAGE_REQUEST);
            } catch (Exception exception) {
                Log.e(TAG, "Unable to open the system image picker", exception);
                UnityPlayer.UnitySendMessage(callbackObject, "OnGalleryImagePickFailed", "picker-unavailable");
            }
        });
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != PICK_IMAGE_REQUEST) {
            return;
        }

        // Return through Android's existing task instead of relaunching Unity.
        Log.i(TAG, "Picker returned");
        // Horizon keeps Unity paused behind its 2D shell. Resume only our existing task.
        android.app.ActivityManager manager = getSystemService(android.app.ActivityManager.class);
        try {
            for (android.app.ActivityManager.AppTask task : manager.getAppTasks()) {
                if (task.getTaskInfo().taskId == getTaskId()) {
                    task.moveToFront();
                    break;
                }
            }
        } catch (SecurityException | IllegalArgumentException denied) {
            Log.w(TAG,"Unable to foreground Unity task",denied);
        }
        Uri uri = data != null ? data.getData() : null;
        if (resultCode == Activity.RESULT_OK && uri != null) {
            int flags = data.getFlags() &
                (Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION);
            try {
                getContentResolver().takePersistableUriPermission(uri, flags);
            } catch (Exception ignored) {
                // Some providers grant access only for this activity result. Reading still works.
            }
            UnityPlayer.UnitySendMessage(callbackObject, "OnGalleryImagePicked", uri.toString());
        } else {
            UnityPlayer.UnitySendMessage(callbackObject, "OnGalleryImagePickCancelled", "");
        }
    }

    /** Called from C# after the picker callback. Returns null for an invalid or oversized image. */
    public byte[] readGalleryImageBytes(String uriText) {
        if (uriText == null || uriText.isEmpty()) {
            return null;
        }

        try (InputStream input = getContentResolver().openInputStream(Uri.parse(uriText));
             ByteArrayOutputStream output = new ByteArrayOutputStream()) {
            if (input == null) {
                return null;
            }

            byte[] buffer = new byte[64 * 1024];
            int total = 0;
            int count;
            while ((count = input.read(buffer)) != -1) {
                if (count == 0) {
                    continue;
                }
                total += count;
                if (total > MAX_IMAGE_BYTES) {
                    return null;
                }
                output.write(buffer, 0, count);
            }
            byte[] raw = output.toByteArray();
            if (raw.length > 12 && raw[4]=='f' && raw[5]=='t' && raw[6]=='y' && raw[7]=='p') {
                android.graphics.Bitmap photo = android.graphics.ImageDecoder.decodeBitmap(
                    android.graphics.ImageDecoder.createSource(java.nio.ByteBuffer.wrap(raw)),
                    (decoder, info, source) -> {
                        int w=info.getSize().getWidth(), h=info.getSize().getHeight();
                        float scale=Math.min(1f,2048f/Math.max(w,h));
                        decoder.setTargetSize(Math.max(1,Math.round(w*scale)),Math.max(1,Math.round(h*scale)));
                        decoder.setAllocator(android.graphics.ImageDecoder.ALLOCATOR_SOFTWARE);
                    });
                output.reset();
                photo.compress(android.graphics.Bitmap.CompressFormat.JPEG,97,output);
                photo.recycle();
                return output.toByteArray();
            }
            return raw;
        } catch (Exception ignored) {
            return null;
        }
    }
    private volatile Live live;
    public synchronized String startLive() throws Exception {
        stopLive();
        Live session=new Live();
        live=session;
        new Thread(session,"PinchDropLive").start();
        return session.address();
    }
    public synchronized void stopLive() {
        Live old=live;
        live=null;
        if(old!=null) old.close();
    }
    public boolean liveDemand(String state, boolean busy) {
        Live s=live;
        if(s==null) return false;
        s.state=state;
        s.busy=busy;
        return s.demand.getAndSet(false);
    }
    public void publishLive(byte[] jpg) { Live s=live; if(s!=null) s.frame=jpg; }
    public byte[] takeLivePhoto() { Live s=live; return s==null?null:s.photo.getAndSet(null); }
    public String takeLiveCommand() { Live s=live; return s==null?null:s.command.getAndSet(null); }

    static final class Live implements Runnable {
        final String pin=String.valueOf(10000000+new java.security.SecureRandom().nextInt(90000000));
        final ServerSocket server=new ServerSocket(8765,5);
        final AtomicBoolean demand=new AtomicBoolean();
        final AtomicReference<byte[]> photo=new AtomicReference<>();
        final AtomicReference<String> command=new AtomicReference<>();
        volatile String state="Ready";
        volatile boolean busy;
        volatile byte[] frame;
        volatile Socket client;
        Live() throws IOException {}
        String address(){
            StringBuilder result=new StringBuilder();
            try {
                for(NetworkInterface n: Collections.list(NetworkInterface.getNetworkInterfaces()))
                    for(InetAddress a: Collections.list(n.getInetAddresses()))
                        if(a instanceof Inet4Address && !a.isLoopbackAddress())
                            result.append(a.getHostAddress()).append(":8765 ");
            } catch(SocketException ignored) {}
            return result.toString()+"\nPIN  "+pin;
        }
        void close(){
            try { server.close(); } catch(IOException ignored) {}
            try { Socket c=client; if(c!=null)c.close(); } catch(IOException ignored) {}
        }
        public void run(){
            while(!server.isClosed()){
                try(Socket c=server.accept()){
                    client=c;
                    if(server.isClosed())return;
                    c.setSoTimeout(4000);
                    handle(c);
                } catch(IOException ignored) { /* disconnected or timed out */ }
                finally { client=null; }
            }
        }
        String line(InputStream in)throws IOException{
            StringBuilder b=new StringBuilder();
            while(b.length()<4096){
                int x=in.read();
                if(x<0)throw new EOFException();
                if(x==10)return b.toString().trim();
                b.append((char)x);
            }
            throw new IOException("header");
        }
        void handle(Socket c)throws IOException{
            InputStream in=new BufferedInputStream(c.getInputStream());
            String request=line(in);
            int length=0;
            boolean auth=false;
            for(int i=0;;i++){
                if(i>=48)return;
                String h=line(in);
                if(h.isEmpty())break;
                int sep=h.indexOf(':');
                if(sep<=0)return;
                String val=h.substring(sep+1).trim();
                if(h.substring(0,sep).equalsIgnoreCase("X-Pair"))auth=pin.equals(val);
                if(h.substring(0,sep).equalsIgnoreCase("Content-Length")){
                    try { length=Integer.parseInt(val); } catch(NumberFormatException bad){return;}
                }
            }
            byte[] data=null;
            String type="text/plain";
            int status=200;
            if(request.startsWith("GET / HTTP/")){
                data=PAGE.getBytes("UTF-8"); type="text/html; charset=utf-8";
            } else if(!auth){
                status=403;
                try { Thread.sleep(300); } catch(InterruptedException e){return;}
            } else if(request.startsWith("GET /frame HTTP/")){
                demand.set(true);
                data=frame;
                type="image/jpeg";
                if(data==null)status=204;
            } else if(busy || photo.get()!=null || command.get()!=null)status=409;
            else if(request.startsWith("POST /photo HTTP/") && length>0 && length<=6000000){
                byte[] raw=new byte[length];
                new DataInputStream(in).readFully(raw);
                android.graphics.BitmapFactory.Options opts=new android.graphics.BitmapFactory.Options();
                opts.inJustDecodeBounds=true;
                android.graphics.BitmapFactory.decodeByteArray(raw,0,length,opts);
                if(!"image/jpeg".equals(opts.outMimeType)||opts.outWidth<2||opts.outHeight<2||
                   opts.outWidth>2048||opts.outHeight>2048)status=400;
                else photo.set(raw);
            } else if(request.matches("POST /(previous|next|plus|minus|reset) HTTP/1\\.[01]") && length==1){
                in.read();
                command.set(request.split(" ")[1].substring(1));
            } else status=400;
            OutputStream out=c.getOutputStream();
            out.write(("HTTP/1.1 "+status+" Result\r\nContent-Type: "+type+"\r\nCache-Control: no-store\r\nX-Frame-Options: DENY\r\nConnection: close\r\nX-State: "+(auth?state:"")+"\r\nContent-Length: "+(data==null?0:data.length)+"\r\n\r\n").getBytes("US-ASCII"));
            if(data!=null)out.write(data);
        }
        static final String PAGE="<!doctype html><html lang=zh><meta charset=utf-8><meta name=viewport content=\"width=device-width, initial-scale=1, viewport-fit=cover\"><title>PinchDrop Live</title>\n<style>*{box-sizing:border-box}body{margin:auto;max-width:850px;background:radial-gradient(ellipse at top left,#254768,transparent 58%),#101328;color:white;font:16px system-ui;padding:22px 16px;min-height:100vh}h1{letter-spacing:-1px;font-size:25px}em{font:600 13px system-ui;color:#79f9de;letter-spacing:2px}img{width:100%;aspect-ratio:4/3;object-fit:contain;background:#091221;border-radius:22px}button,input,label{color:white;border:1px solid #ffffff38;background:#ffffff16;border-radius:16px;font:600 16px system-ui;padding:14px;text-align:center;min-width:0;flex:1}div,form{display:flex;gap:8px;margin:14px 0}label,form button{background:linear-gradient(120deg,#137d95,#6944b9)}p{color:#bdd1e4;font-size:14px}button:active{background:#5470a1}</style>\n<h1>PinchDrop &nbsp;<em>● LIVE</em></h1><form id=pair><input id=code maxlength=8 inputmode=numeric placeholder=头显配对码 required><button>连接头显</button></form><p id=msg>仅在可信网络使用 · 本地连接未加密</p>\n<section hidden id=deck><img id=view><div><button data-c=previous>上一张</button><button data-c=next>下一张</button></div><div><button data-c=minus>−</button><button data-c=reset>100%</button><button data-c=plus>＋</button></div><div><label>选取照片<input hidden type=file accept=\"image/*\"></label><label>拍照投影<input hidden type=file accept=\"image/*\" capture=environment></label></div><p>长按画面保存快照 · 录像请使用 iPhone 屏幕录制</p></section>\n<script>\nlet token='',url='',running=false;\nasync function api(path,body){let r=await fetch('/'+path,{method:body?'POST':'GET',headers:{'X-Pair':token},body,cache:'no-store'});if(!r.ok)throw Error(r.status===403?'配对码失效':r.status===409?'头显忙，请稍后再试':'连接失败');return r}\nasync function tick(){try{let r=await api('frame');pair.hidden=true;deck.hidden=false;if(r.status===200){let u=URL.createObjectURL(await r.blob());view.src=u;URL.revokeObjectURL(url);url=u}msg.textContent='已连接 · '+r.headers.get('X-State');setTimeout(tick,100)}catch(e){msg.textContent=e.message;running=false;pair.hidden=false;deck.hidden=true}}\npair.onsubmit=e=>{e.preventDefault();if(!running){token=code.value;running=true;tick()}};\nfor(let b of document.querySelectorAll('[data-c]'))b.onclick=()=>api(b.dataset.c,'1').catch(e=>alert(e.message));\nfor(let f of document.querySelectorAll('[type=file]'))f.onchange=async()=>{let file=f.files[0];if(!file)return;let u=URL.createObjectURL(file);try{let img=new Image();img.src=u;await img.decode();let c=document.createElement('canvas'),s=Math.min(1,1800/Math.max(img.width,img.height));c.width=img.width*s;c.height=img.height*s;c.getContext('2d').drawImage(img,0,0,c.width,c.height);let blob=await new Promise(ok=>c.toBlob(ok,'image/jpeg',.95));if(!blob)throw Error('照片无法转换');await api('photo',blob)}catch(e){alert(e.message)}finally{URL.revokeObjectURL(u);f.value=''}};\n</script>";
    }
}
