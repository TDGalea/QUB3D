// QubMac: what the Mac player needs beyond Unity.
//  - Game controllers, read through Apple's GameController framework, so the buttons come out the
//    same as on Android (Unity's legacy input numbers them its own way on the Mac).
//  - Controller rumble, through Core Haptics.
//  - A minimum window size.
// Build with Native/macOS/build.sh; the result goes to Assets/Plugins/macOS/QubMac.bundle.
#import <AppKit/AppKit.h>
#import <GameController/GameController.h>
#import <CoreHaptics/CoreHaptics.h>

// Buttons, as bits, numbered like Unity's JoystickButtonN on Android (A 0, B 1, X 2, Y 3, ...).
enum { A = 0, B, X, Y, L1, R1, L2, R2, L3, R3, Menu, Options };
// D-pad, as bits above the buttons.
enum { Up = 16, Down, Left, Right };

static void Set (int *bits, int bit, GCControllerButtonInput *b) {
    if (b != nil && b.isPressed) *bits |= 1 << bit;
}

// GameController hands input over on each controller's handler queue, the main queue by default.
// Give each its own, so reading the pad doesn't depend on how Unity runs the main thread.
static dispatch_queue_t queue;
static void Prepare (GCController *c) {
    if (queue == nil) queue = dispatch_queue_create ("uk.co.tdgalea.qubmac.pad", DISPATCH_QUEUE_SERIAL);
    if (c.handlerQueue != queue) c.handlerQueue = queue;
}

// Every connected pad combined: the pressed buttons and d-pad directions, and the left stick.
int QubPad_State (float *stickX, float *stickY) {
    int bits = 0;
    float sx = 0, sy = 0;
    for (GCController *c in [GCController controllers]) {
        Prepare (c);
        GCExtendedGamepad *g = c.extendedGamepad;
        if (g == nil) continue;
        Set (&bits, A, g.buttonA);
        Set (&bits, B, g.buttonB);
        Set (&bits, X, g.buttonX);
        Set (&bits, Y, g.buttonY);
        Set (&bits, L1, g.leftShoulder);
        Set (&bits, R1, g.rightShoulder);
        Set (&bits, L2, g.leftTrigger);
        Set (&bits, R2, g.rightTrigger);
        Set (&bits, L3, g.leftThumbstickButton);
        Set (&bits, R3, g.rightThumbstickButton);
        Set (&bits, Menu, g.buttonMenu);
        Set (&bits, Options, g.buttonOptions);
        Set (&bits, Up, g.dpad.up);
        Set (&bits, Down, g.dpad.down);
        Set (&bits, Left, g.dpad.left);
        Set (&bits, Right, g.dpad.right);
        float x = g.leftThumbstick.xAxis.value, y = g.leftThumbstick.yAxis.value;
        if (fabsf (x) > fabsf (sx)) sx = x;
        if (fabsf (y) > fabsf (sy)) sy = y;
    }
    if (stickX) *stickX = sx;
    if (stickY) *stickY = sy;
    return bits;
}

int QubPad_Count (void) {
    int n = 0;
    for (GCController *c in [GCController controllers]) if (c.extendedGamepad != nil) n++;
    return n;
}

// ---- Rumble. One haptic engine per controller (its default locality: the handles, or the pad as a
// whole), started on first use and kept; the controllers' own objects come and go with connections.

static NSMapTable<GCController *, CHHapticEngine *> *engines;

static CHHapticEngine *Engine (GCController *c) API_AVAILABLE (macos (11.0)) {
    if (engines == nil) engines = [NSMapTable weakToStrongObjectsMapTable];
    CHHapticEngine *e = [engines objectForKey:c];
    if (e != nil) return e;
    if (c.haptics == nil) return nil;
    e = [c.haptics createEngineWithLocality:GCHapticsLocalityDefault];
    if (e == nil) return nil;
    e.playsHapticsOnly = YES;
    __weak CHHapticEngine *weak = e;
    e.resetHandler = ^{ [weak startAndReturnError:nil]; };
    NSError *err = nil;
    if (![e startAndReturnError:&err]) return nil;
    [engines setObject:e forKey:c];
    return e;
}

// Pads that can rumble.
int QubPad_RumbleCount (void) {
    if (@available (macOS 11.0, *)) {
        int n = 0;
        for (GCController *c in [GCController controllers]) if (c.haptics != nil) n++;
        return n;
    }
    return 0;
}

// Rumbles every pad that can, at strength 0..1 for the given seconds.
void QubPad_Rumble (float strength, float seconds) {
    if (@available (macOS 11.0, *)) {
        for (GCController *c in [GCController controllers]) {
            CHHapticEngine *e = Engine (c);
            if (e == nil) continue;
            CHHapticEventParameter *i = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:strength];
            CHHapticEventParameter *sh = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:0.5f];
            CHHapticEvent *ev = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous
                                                             parameters:@[ i, sh ] relativeTime:0 duration:seconds];
            NSError *err = nil;
            CHHapticPattern *pattern = [[CHHapticPattern alloc] initWithEvents:@[ ev ] parameters:@[] error:&err];
            if (pattern == nil) continue;
            id<CHHapticPatternPlayer> player = [e createPlayerWithPattern:pattern error:&err];
            [player startAtTime:CHHapticTimeImmediate error:&err];
        }
    }
}

// The smallest the game's window may be resized to, in points. Returns 0 until there's a window.
int QubWindow_MinSize (float w, float h) {
    int n = 0;
    for (NSWindow *win in NSApp.windows) {
        if (!win.isVisible || !(win.styleMask & NSWindowStyleMaskResizable)) continue;
        win.contentMinSize = NSMakeSize (w, h);
        n++;
    }
    return n;
}
