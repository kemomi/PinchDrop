package com.pinchdrop.quest;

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
            return output.toByteArray();
        } catch (Exception ignored) {
            return null;
        }
    }
}
