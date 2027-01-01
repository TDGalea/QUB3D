using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;
using System;
using UnityEngine.UI;

public class LevelController : MonoBehaviour {

	public GameObject camera2D, camera3D, nextTileDisplay, gameOverPanel, pausePanel, highscoreText, glitter, muteBtn, unMuteBtn,musicOnBtn,musicOffBtn, vibEnablerBtn, vibDisablBtn, backGroundMusicController;
	public AudioClip clickAudio, playBkMusic, overBkMusic;
	[HideInInspector]
	public Game gameScript;
	[HideInInspector]
	public AudioSource aud, bkAud;

	private bool gameOver=false;


	GameController gameControllerScript; 

	void Awake(){
		GameAudio.TakeOverSceneMusic (backGroundMusicController.GetComponent<AudioSource> ());
		gameControllerScript = GameObject.FindGameObjectWithTag ("GameDataController").GetComponent<GameController> ();
		switch (gameControllerScript.cameraType) {
		case 2:
			camera2D.SetActive (true);
			camera3D.SetActive (false);
			Vector3 temp = nextTileDisplay.transform.position;
			temp.z = -1.1f;
			temp.x = -1;
			nextTileDisplay.transform.position = temp;
			break;
		case 3:
			camera2D.SetActive (false);
			camera3D.SetActive (true);
			Vector3 tmp = nextTileDisplay.transform.position;
			tmp.z = 0;
			tmp.x = -1.5f;
			nextTileDisplay.transform.position = tmp;
			break;
		default:
			camera2D.SetActive (false);
			camera3D.SetActive (true);
			break;
		}
	}

	void Start(){
		aud = GetComponent<AudioSource> ();
		bkAud = backGroundMusicController.GetComponent<AudioSource> ();
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			muteBtn.SetActive (true);
			unMuteBtn.SetActive (false);
		} 
		else {
			muteBtn.SetActive (false);
			unMuteBtn.SetActive (true);		
		}
		if (PlayerPrefs.GetInt ("BkMusicEnabled") == 1) {
			musicOffBtn.SetActive (true);
			musicOnBtn.SetActive (false);
			GameAudio.PlayGameplayMusic ();
		} 
		else {
			musicOffBtn.SetActive (false);
			musicOnBtn.SetActive (true);
			GameAudio.StopMusic ();
		}
		ShowVibration ();
	}

	// The vibration toggle shows only while there's something to vibrate (a phone, a pad that rumbles).
	void ShowVibration () {
		bool show = Haptics.Available, on = PlayerPrefs.GetInt ("VibrationEnabled") == 1;
		vibEnablerBtn.SetActive (show && on);             // (named backwards: "Enabler" shows while it's on)
		vibDisablBtn.SetActive (show && !on);
	}

	// Back (Escape / Android back) or the Pause key: pause, or resume if already paused. Back is
	// left alone while it's cancelling a blue colour pick or a menu overlay (name entry) is open.
	void Update(){
		if (pausePanel.activeInHierarchy) ShowVibration ();
		if (gameOver || KeyNav.Modal != null) return;
		bool back = (pausePanel.activeSelf ? Controls.MenuBackPressed () : Controls.BackPressed ()) && !gameScript.BackConsumed && !gameScript.pickingColour;
		if (back || Controls.Pressed (GameAction.Pause) || Controls.StartPressed ()) {
			if (pausePanel.activeSelf) UnPause ();
			else Pause ();
		}
	}

	public void GameOver(int score){
		gameScript.enabled = false;
		gameOver = true;
		Game.DeleteSave (GameMode.Practice);       // nothing to continue
		Debug.Log ("Game Over");
		GameAudio.StopMusic ();                   // game over screen has no music
		StartCoroutine (GameEnd (score));
	}
	IEnumerator GameEnd(int score){
		yield return new WaitForSeconds(0.5f);
		gameOverPanel.SetActive (true);
		SetHighscore (score);
	}



	public void Pause(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		pausePanel.SetActive (true);
		Time.timeScale = 0;
	}

	public void UnPause(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		Time.timeScale = 1;
		pausePanel.SetActive (false);
	}

	public void Mute(){
		PlayerPrefs.SetInt ("SoundEnabled", 0);
		muteBtn.SetActive (false);
		unMuteBtn.SetActive (true);
	}
	public void UnMute(){
		PlayerPrefs.SetInt ("SoundEnabled", 1);
		GameAudio.Click ();
		muteBtn.SetActive (true);
		unMuteBtn.SetActive (false);
	}

	public void MusicOff(){
		PlayerPrefs.SetInt ("BkMusicEnabled", 0);
		musicOffBtn.SetActive (false);
		musicOnBtn.SetActive (true);
		GameAudio.StopMusic ();
	}
	public void MusicOn(){
		PlayerPrefs.SetInt ("BkMusicEnabled", 1);
		musicOffBtn.SetActive (true);
		musicOnBtn.SetActive (false);
		GameAudio.SetMusicEnabled (true);
	}


	public void VibEnable(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		PlayerPrefs.SetInt ("VibrationEnabled", 0);
		ShowVibration ();
	}
	public void VibDisable(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		PlayerPrefs.SetInt ("VibrationEnabled", 1);
		Haptics.Confirm ();
		ShowVibration ();
	}

	public void Restart(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		Time.timeScale = 1;
		SceneManager.LoadScene("Game_Scene");
	}

	public void MainMenu(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		Time.timeScale = 1;
		if (!gameOver && gameScript != null) gameScript.SaveState ();     // continue it later from the menu
		SimpleSceneFader.ChangeSceneWithFade("Main_Menu");
	}

	// Arcade and practice have separate top-10 tables. A score that places asks for a name first.
	void SetHighscore(int currentGameScore){
		bool practice = GameMode.Practice;
		string detail = practice
			? "S" + gameScript.practiceSpeed + " C" + gameScript.practiceColours
			: "LV " + gameScript.level;
		int rank = Leaderboard.RankFor (practice, currentGameScore);
		if (rank == 0) return;
		Text style = highscoreText.GetComponent<Text> ();
		NameEntry.Show (gameOverPanel.GetComponentInParent<Canvas> ().rootCanvas, style.font, rank, Leaderboard.LastName, name => {
			Leaderboard.Submit (practice, currentGameScore, name, detail);
			if (!practice) GlobalScores.Submit (name, currentGameScore, gameScript.level, gameScript.playTime, gameScript.piecesPlaced);
			if (rank == 1) {
				highscoreText.gameObject.SetActive (true);
				Instantiate (glitter, transform.position, Quaternion.identity);
			}
		});
	}

}
