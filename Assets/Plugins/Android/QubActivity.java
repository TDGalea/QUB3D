package uk.co.tdgalea.qub3d;

import android.app.UiModeManager;
import android.content.Context;
import android.content.pm.ActivityInfo;
import android.content.pm.PackageManager;
import android.content.res.Configuration;
import android.os.Bundle;
import android.os.SystemClock;
import android.view.InputDevice;
import android.view.KeyEvent;
import android.view.MotionEvent;

import com.unity3d.player.UnityPlayerActivity;

// The game's activity: Unity's own, plus two things Unity doesn't do.
//  - Remote media keys (rewind, play/pause, fast-forward, previous, next) never reach Unity's input,
//    so they're caught here and counted; Controls.cs reads them with keyState().
//  - Game controllers report their d-pad as a hat axis (and the left stick as X/Y), which Unity's key
//    input never sees. Both are turned into ordinary d-pad key presses here, so they act as arrow keys.
//  - The kind of device, so phones stay portrait while TVs (and tablets) can be landscape.
public class QubActivity extends UnityPlayerActivity {
    public static final int Phone = 0, Tablet = 1, Tv = 2;

    // Order matches Controls.cs RemoteKey: rewind, play/pause, fast-forward, previous, next.
    static final int[] Codes = {
        KeyEvent.KEYCODE_MEDIA_REWIND, KeyEvent.KEYCODE_MEDIA_PLAY_PAUSE, KeyEvent.KEYCODE_MEDIA_FAST_FORWARD,
        KeyEvent.KEYCODE_MEDIA_PREVIOUS, KeyEvent.KEYCODE_MEDIA_NEXT
    };
    static final int[] presses = new int[Codes.length];
    static final boolean[] held = new boolean[Codes.length];
    static int deviceKind = Phone;

    @Override
    protected void onCreate (Bundle savedInstanceState) {
        deviceKind = Classify (this);
        // Settle the orientation before Unity draws anything, so a phone never starts sideways.
        if (deviceKind == Phone) setRequestedOrientation (ActivityInfo.SCREEN_ORIENTATION_USER_PORTRAIT);
        else if (deviceKind == Tv) setRequestedOrientation (ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE);
        super.onCreate (savedInstanceState);
    }

    static int Classify (Context c) {
        UiModeManager ui = (UiModeManager) c.getSystemService (Context.UI_MODE_SERVICE);
        if (ui != null && ui.getCurrentModeType () == Configuration.UI_MODE_TYPE_TELEVISION) return Tv;
        PackageManager pm = c.getPackageManager ();
        if (pm.hasSystemFeature (PackageManager.FEATURE_LEANBACK) || pm.hasSystemFeature ("amazon.hardware.fire_tv")) return Tv;
        if (c.getResources ().getConfiguration ().smallestScreenWidthDp >= 600) return Tablet;
        return Phone;
    }

    static int Index (int code) {
        if (code == KeyEvent.KEYCODE_MEDIA_PLAY || code == KeyEvent.KEYCODE_MEDIA_PAUSE) code = KeyEvent.KEYCODE_MEDIA_PLAY_PAUSE;
        for (int i = 0; i < Codes.length; i++) if (Codes [i] == code) return i;
        return -1;
    }

    @Override
    public boolean dispatchKeyEvent (KeyEvent e) {
        int i = Index (e.getKeyCode ());
        if (i < 0) return super.dispatchKeyEvent (e);
        synchronized (presses) {
            if (e.getAction () == KeyEvent.ACTION_DOWN) {
                if (e.getRepeatCount () == 0) presses [i]++;
                held [i] = true;
            } else if (e.getAction () == KeyEvent.ACTION_UP) {
                held [i] = false;
            }
        }
        return true;                       // handled: don't also start the music player
    }

    // Press counts for each key, then a bit mask of the keys held right now.
    public static int[] keyState () {
        synchronized (presses) {
            int[] s = new int[Codes.length + 1];
            int mask = 0;
            for (int i = 0; i < Codes.length; i++) {
                s [i] = presses [i];
                if (held [i]) mask |= 1 << i;
            }
            s [Codes.length] = mask;
            return s;
        }
    }

    public static int deviceKind () { return deviceKind; }

    // ---------------------------------------------------------------- controller d-pad / stick

    int padX, padY;                        // direction now pressed on each axis: -1, 0 or 1

    @Override
    public boolean dispatchGenericMotionEvent (MotionEvent e) {
        if ((e.getSource () & InputDevice.SOURCE_JOYSTICK) != InputDevice.SOURCE_JOYSTICK || e.getAction () != MotionEvent.ACTION_MOVE)
            return super.dispatchGenericMotionEvent (e);
        int x = Direction (e.getAxisValue (MotionEvent.AXIS_HAT_X), e.getAxisValue (MotionEvent.AXIS_X), padX);
        int y = Direction (e.getAxisValue (MotionEvent.AXIS_HAT_Y), e.getAxisValue (MotionEvent.AXIS_Y), padY);
        if (x != padX) {
            if (padX != 0) SendKey (KeyEvent.ACTION_UP, padX < 0 ? KeyEvent.KEYCODE_DPAD_LEFT : KeyEvent.KEYCODE_DPAD_RIGHT, e);
            padX = x;
            if (x != 0) SendKey (KeyEvent.ACTION_DOWN, x < 0 ? KeyEvent.KEYCODE_DPAD_LEFT : KeyEvent.KEYCODE_DPAD_RIGHT, e);
        }
        if (y != padY) {
            if (padY != 0) SendKey (KeyEvent.ACTION_UP, padY < 0 ? KeyEvent.KEYCODE_DPAD_UP : KeyEvent.KEYCODE_DPAD_DOWN, e);
            padY = y;
            if (y != 0) SendKey (KeyEvent.ACTION_DOWN, y < 0 ? KeyEvent.KEYCODE_DPAD_UP : KeyEvent.KEYCODE_DPAD_DOWN, e);
        }
        return true;
    }

    // The hat is digital; the stick counts once pushed past half way and lets go under a third.
    static int Direction (float hat, float stick, int was) {
        if (hat <= -0.5f) return -1;
        if (hat >= 0.5f) return 1;
        float on = 0.5f, off = 0.33f;
        if (was < 0 && stick <= -off) return -1;
        if (was > 0 && stick >= off) return 1;
        if (stick <= -on) return -1;
        if (stick >= on) return 1;
        return 0;
    }

    void SendKey (int action, int code, MotionEvent from) {
        long now = SystemClock.uptimeMillis ();
        super.dispatchKeyEvent (new KeyEvent (now, now, action, code, 0, 0, from.getDeviceId (), 0, 0, InputDevice.SOURCE_DPAD));
    }
}
