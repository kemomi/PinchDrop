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
import java.io.InputStream;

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
}
