using UnityEngine;

// Cube-destroy explosions. Every destroyed cube spawns one: two bursts of big additive "flash" sprites,
// two bursts of 30 large stars, and a point light. The stars are what costs: a 14-cube clear stacks
// ~800 overlapping transparent quads, which took a Fire Stick from 30 fps to 7 and an older phone to 21.
// (The flash and light alone don't drop a frame.) So the star count adapts to the device: FxQuality
// watches frame times while explosions are alive and halves the stars after a slow clear, or eases them
// back up after smooth ones. Fast devices keep the full effect; slow ones settle within a clear or two.
public partial class Game {

	GameObject SpawnExplosion (int colour, Vector3 pos) {
		GameObject boom = Instantiate (explosions [colour - 1], pos, Quaternion.identity);
		float scale = FxQuality.StarScale;
		if (scale < 0.999f)
			foreach (var ps in boom.GetComponentsInChildren<ParticleSystem> ()) {
				if (ps.gameObject == boom) continue;           // the root system is the flash: leave it
				var em = ps.emission;
				for (int i = 0; i < em.burstCount; i++) {
					var b = em.GetBurst (i);
					b.count = Mathf.Max (2f, Mathf.Round (b.count.constantMax * scale));
					em.SetBurst (i, b);
				}
			}
		Destroy (boom, 1.5f);
		FxQuality.Exploded ();
		return boom;
	}
}

public class FxQuality : MonoBehaviour {
	const string Pref = "FxStarScale";
	const float MinScale = 1f / 16f;
	const float Linger = 1.2f;         // an explosion's stars are on screen about this long

	static FxQuality inst;
	static float starScale = -1f;
	public static bool Forced;         // set by the debugFx extra: no adapting

	public static float StarScale {
		get {
			if (starScale < 0f) starScale = Mathf.Clamp (PlayerPrefs.GetFloat (Pref, 1f), MinScale, 1f);
			return starScale;
		}
	}

	// Testing: --ei debugFx 25 pins the stars at 25%; --ei debugFx 0 forgets the learnt level and adapts afresh.
	public static void Debug (int percent) {
		if (percent > 0) { starScale = Mathf.Clamp (percent / 100f, MinScale, 1f); Forced = true; }
		else { PlayerPrefs.DeleteKey (Pref); starScale = 1f; Forced = false; }
	}

	public static void Exploded () {
		if (inst == null) inst = new GameObject ("FxQuality").AddComponent<FxQuality> ();
		inst.busyUntil = Time.unscaledTime + Linger;
	}

	float busyUntil;
	float calm = -1f;                  // typical frame time outside clears
	float busySum; int busyFrames;
	static int smoothRun;

	void Update () {
		float dt = Time.unscaledDeltaTime;
		if (Time.timeScale == 0f || dt > 0.5f) return;   // paused, or a hitch from loading: ignore
		if (Time.unscaledTime < busyUntil) {
			busySum += dt; busyFrames++;
			return;
		}
		if (busyFrames > 0) { Judge (busySum / busyFrames); busySum = 0; busyFrames = 0; }
		calm = calm < 0f ? dt : Mathf.Lerp (calm, dt, 0.05f);
	}

	void Judge (float busy) {
		if (Forced || calm <= 0f || busyFrames < 4) return;
		float old = StarScale;
		if (busy > calm * 1.3f) { starScale = Mathf.Max (MinScale, old * 0.5f); smoothRun = 0; }   // clear was choppy
		else if (busy < calm * 1.1f && ++smoothRun >= 3) { starScale = Mathf.Min (1f, old * 1.25f); smoothRun = 0; }   // three smooth ones: try a little more
		else if (busy >= calm * 1.1f) smoothRun = 0;
		if (starScale != old) { PlayerPrefs.SetFloat (Pref, starScale); PlayerPrefs.Save (); }
		UnityEngine.Debug.Log ("FXPERF calm=" + (calm * 1000f).ToString ("F1") + "ms clear=" + (busy * 1000f).ToString ("F1") + "ms stars=" + old.ToString ("F3") + "->" + starScale.ToString ("F3"));
	}
}
