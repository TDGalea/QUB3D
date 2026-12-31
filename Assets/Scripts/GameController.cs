using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

public class GameController : MonoBehaviour {

	[HideInInspector]
	public int cameraType;

	void Start () {
		// First-run defaults (practice speed/colours default in GameMode).
		if (!PlayerPrefs.HasKey ("CameraType")) PlayerPrefs.SetInt ("CameraType", 3);            // 3: 3D ;; 2: 2D
		if (!PlayerPrefs.HasKey ("SoundEnabled")) PlayerPrefs.SetInt ("SoundEnabled", 1);
		if (!PlayerPrefs.HasKey ("BkMusicEnabled")) PlayerPrefs.SetInt ("BkMusicEnabled", 1);
		if (!PlayerPrefs.HasKey ("VibrationEnabled")) PlayerPrefs.SetInt ("VibrationEnabled", 1);

		DontDestroyOnLoad (this.gameObject);

		ScreenShape.ApplyOrientation ();          // phones portrait, TVs landscape, tablets either

		cameraType = PlayerPrefs.GetInt ("CameraType");
		SceneManager.LoadScene ("Main_Menu");
	}
}
