// QUB3D's browser side: game controllers through the Gamepad API, pad rumble, and phone vibration.
// Pads with the browser's "standard" mapping (nearly all of them in Chrome, Edge and Safari; most in
// Firefox) read as on Android: see Pad.cs for the key numbers.
mergeInto(LibraryManager.library, {

  // Every pad's buttons as Android's keys (bits 0-11) and its d-pad as bits 16-19 (up, down, left,
  // right); the left stick pushed furthest, up positive, into *x / *y.
  QubWeb_PadState: function (xPtr, yPtr) {
    // standard mapping: A B X Y L1 R1 L2 R2 Back Start L3 R3 -> A B X Y L1 R1 L2 R2 Options Menu L3 R3
    var map = [0, 1, 2, 3, 4, 5, 6, 7, 11, 10, 8, 9];
    var pads = navigator.getGamepads ? navigator.getGamepads() : [];
    var bits = 0, bx = 0, by = 0;
    for (var i = 0; i < pads.length; i++) {
      var p = pads[i];
      if (!p || !p.connected) continue;
      var b = p.buttons;
      var standard = p.mapping === "standard";
      var n = standard ? map.length : Math.min(6, map.length);   // other layouts: trust the face buttons only
      for (var k = 0; k < n && k < b.length; k++) if (b[k].pressed) bits |= 1 << map[k];
      if (standard && b.length > 15) {
        if (b[12].pressed) bits |= 1 << 16;
        if (b[13].pressed) bits |= 1 << 17;
        if (b[14].pressed) bits |= 1 << 18;
        if (b[15].pressed) bits |= 1 << 19;
      }
      var x = p.axes.length > 0 ? p.axes[0] : 0, y = p.axes.length > 1 ? -p.axes[1] : 0;
      if (x * x + y * y > bx * bx + by * by) { bx = x; by = y; }
    }
    HEAPF32[xPtr >> 2] = bx;
    HEAPF32[yPtr >> 2] = by;
    return bits;
  },

  // Pads the browser can rumble (Chrome and Edge; Firefox and Safari can't).
  QubWeb_RumbleCount: function () {
    var pads = navigator.getGamepads ? navigator.getGamepads() : [];
    var n = 0;
    for (var i = 0; i < pads.length; i++) {
      var p = pads[i];
      if (p && p.connected && p.vibrationActuator && p.vibrationActuator.playEffect) n++;
    }
    return n;
  },

  QubWeb_Rumble: function (strength, seconds) {
    var pads = navigator.getGamepads ? navigator.getGamepads() : [];
    for (var i = 0; i < pads.length; i++) {
      var p = pads[i];
      if (!p || !p.connected || !p.vibrationActuator || !p.vibrationActuator.playEffect) continue;
      try {
        var r = p.vibrationActuator.playEffect("dual-rumble",
          { duration: Math.round(seconds * 1000), strongMagnitude: strength, weakMagnitude: strength });
        if (r && r.catch) r.catch(function () {});
      } catch (e) {}
    }
  },

  // Android browsers vibrate the phone; desktop ones have navigator.vibrate but nothing to move.
  QubWeb_PhoneVibrates: function () {
    return (typeof navigator.vibrate === "function" && /Android/i.test(navigator.userAgent)) ? 1 : 0;
  },

  QubWeb_Vibrate: function (ms) {
    try { navigator.vibrate(ms); } catch (e) {}
  },
});
