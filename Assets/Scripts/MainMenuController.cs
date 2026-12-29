using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour {

	public GameObject mainMenuBtns, settingsPanel, highscorePanel,colorIncBtn,colorDecBtn,speedIncBtn,speedDecBtn,backGroundMusicController;
	public Text currentColorsValue, currentSpeedValue, cameraView, soundEnabled, vibrationEnabled, bkMusicEnabled;
	public Text[] highScoreTxt=new Text[7];

	private bool inSettings=false,inHighscore=false;
	GameObject modePanel;                 // Play -> Arcade / Practice (+ practice colours & speed), built in code
	Text arcadeTab, practiceTab;          // highscore panel tabs, built in code
	bool showingPracticeBoard = false;

	AudioSource aud,bkAud;
	GameController gameControllerScript; 

	void Awake(){
		GameAudio.TakeOverSceneMusic (backGroundMusicController.GetComponent<AudioSource> ());
	}

	void Start(){
		gameControllerScript = GameObject.FindGameObjectWithTag ("GameDataController").GetComponent<GameController> ();
		aud = GetComponent<AudioSource> ();
		bkAud = backGroundMusicController.GetComponent<AudioSource> ();
		cameraView.text=PlayerPrefs.GetInt ("CameraType").ToString()+"D";
		if(PlayerPrefs.GetInt ("SoundEnabled")==1){
			soundEnabled.text="ON";
		}
		else{
			soundEnabled.text="OFF";
		}
		if(PlayerPrefs.GetInt ("BkMusicEnabled")==1){
			bkMusicEnabled.text="ON";
			GameAudio.PlayMenuMusic ();
		}
		else{
			bkMusicEnabled.text="OFF";
			GameAudio.StopMusic ();
		}
		if(PlayerPrefs.GetInt ("VibrationEnabled")==1){
			vibrationEnabled.text="ON";
		}
		else{
			vibrationEnabled.text="OFF";
		}
		BuildModePanel ();
		BuildHighscoreTabs ();
		SkinMenu ();
		RefreshPracticeFields ();
		HighScoreDisplay ();
	}

	void Update(){
		if (Input.GetKeyDown (KeyCode.Escape)) {
			if (inSettings || inHighscore) {
				MainMenuBtn ();
				inSettings = false;
				inHighscore = false;
			} else {
				Application.Quit ();
			}
		}
	}

	public void StartArcade () { GameMode.Practice = false; NewGame (); }
	public void StartPractice () { GameMode.Practice = true; NewGame (); }

	public void OpenModePanel () {
		GameAudio.Click ();
		mainMenuBtns.SetActive (false);
		modePanel.SetActive (true);
		inSettings = true;                 // so Back / Escape returns to the main buttons
	}

	public void NewGame(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if (modePanel != null) modePanel.SetActive (false);
		GameAudio.PlayGameplayMusic ();          // crossfade starts during the scene fade
		settingsPanel.SetActive (false);
		highscorePanel.SetActive (false);
		mainMenuBtns.SetActive (false);
		SimpleSceneFader.ChangeSceneWithFade("Game_Scene");
	}

	public void HighScore(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		mainMenuBtns.SetActive (false);
		highscorePanel.SetActive (true);
		inHighscore = true;
	}

	public void Settings(){
	    // change game player pref and then call a function to assign re-game variables according to new value player pref
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		mainMenuBtns.SetActive(false);
		settingsPanel.SetActive (true);
		inSettings = true;
	}

	public void Exit(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		Application.Quit ();
	}

	public void MainMenuBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		settingsPanel.SetActive (false);
		if (modePanel != null) modePanel.SetActive (false);
		inSettings = false;
		highscorePanel.SetActive (false);
		inHighscore = false;
		mainMenuBtns.SetActive (true);
	}

	public void ColourValueChangeBtn(int dir){           // -1: fewer colours ;; +1: more (practice mode)
		GameAudio.Click ();
		GameMode.PracticeColours = GameMode.PracticeColours + (dir > 0 ? 1 : -1);
		RefreshPracticeFields ();
	}

	public void SpeedValueChangeBtn(int dir){            // -1: slower ;; +1: faster (practice mode)
		GameAudio.Click ();
		GameMode.PracticeSpeed = GameMode.PracticeSpeed + (dir > 0 ? 1 : -1);
		RefreshPracticeFields ();
	}

	void RefreshPracticeFields () {
		int c = GameMode.PracticeColours, sp = GameMode.PracticeSpeed;
		currentColorsValue.text = c.ToString ();
		currentSpeedValue.text = sp.ToString ();
		colorIncBtn.SetActive (c < GameMode.MaxColours);
		colorDecBtn.SetActive (c > GameMode.MinColours);
		speedIncBtn.SetActive (sp < GameMode.MaxSpeed);
		speedDecBtn.SetActive (sp > GameMode.MinSpeed);
	}

	public void CameraViewChangerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if (PlayerPrefs.GetInt ("CameraType") == 3) {
			PlayerPrefs.SetInt ("CameraType", 2);
		} 
		else {
			PlayerPrefs.SetInt ("CameraType", 3);
		}
		cameraView.text=PlayerPrefs.GetInt ("CameraType").ToString()+"D";
		gameControllerScript.cameraType = PlayerPrefs.GetInt ("CameraType");
	}

	public void BkMusicEnablerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if (PlayerPrefs.GetInt ("BkMusicEnabled") == 1) {
			PlayerPrefs.SetInt ("BkMusicEnabled", 0);
			GameAudio.SetMusicEnabled (false);
		} 
		else {
			PlayerPrefs.SetInt ("BkMusicEnabled", 1);
			GameAudio.SetMusicEnabled (true);
		}
		if(PlayerPrefs.GetInt ("BkMusicEnabled")==1){
			bkMusicEnabled.text="ON";
		}
		else{
			bkMusicEnabled.text="OFF";
		}
	}


	public void SoundEnablerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if ((PlayerPrefs.GetInt ("SoundEnabled") == 1) ){
			PlayerPrefs.SetInt ("SoundEnabled", 0);
		} 
		else {
			PlayerPrefs.SetInt ("SoundEnabled", 1);
		}
		
		if(PlayerPrefs.GetInt ("SoundEnabled")==1){
			soundEnabled.text="ON";
		}
		else{
			soundEnabled.text="OFF";
		}
	}

	public void VibrationEnablerBtn(){
		if (PlayerPrefs.GetInt ("SoundEnabled") == 1) {
			GameAudio.Click ();
		}
		if ((PlayerPrefs.GetInt ("VibrationEnabled") == 1) ){
			PlayerPrefs.SetInt ("VibrationEnabled", 0);
		} 
		else {
			PlayerPrefs.SetInt ("VibrationEnabled", 1);
			Haptics.Confirm ();
		}

		if(PlayerPrefs.GetInt ("VibrationEnabled")==1){
			vibrationEnabled.text="ON";
		}
		else{
			vibrationEnabled.text="OFF";
		}
	}

	void HighScoreDisplay(){
		for (int i = 1; i <= Leaderboard.Size; i++) {
			int sc = Leaderboard.Score (showingPracticeBoard, i);
			string d = Leaderboard.Detail (showingPracticeBoard, i);
			highScoreTxt[i-1].text = i + " : " + sc + (sc > 0 && d != "" ? "   " + d : "");
		}
		if (arcadeTab != null) {
			arcadeTab.color = showingPracticeBoard ? TabOff : Color.white;
			practiceTab.color = showingPracticeBoard ? Color.white : TabOff;
		}
	}

	// ---------------------------------------------------------------- UI built in code
	// (the scenes are still in Unity 5.4's binary format, so new UI is cloned from existing pieces)

	static readonly Color TabOff = new Color (1f, 1f, 1f, 0.35f);

	static Button.ButtonClickedEvent Rewire (Button b, UnityEngine.Events.UnityAction action) {
		b.onClick = new Button.ButtonClickedEvent ();     // drops the scene's persistent wiring
		b.onClick.AddListener (action);
		return b.onClick;
	}

	// Mode panel: a copy of the settings panel holding ARCADE and PRACTICE rows, plus the practice
	// COLOURS and SPEED pickers (moved here from settings). The Play button opens it.
	void BuildModePanel () {
		Transform settingsContent = settingsPanel.transform.Find ("Settings Scroll View/Viewport/Content");
		Transform colourRow = settingsContent.Find ("Field Panel");
		Transform speedRow = settingsContent.Find ("Field Panel (1)");
		Transform toggleRow = settingsContent.Find ("Field Panel (2)");      // "MUSIC  [ON]" row, used as a template

		modePanel = Instantiate (settingsPanel, settingsPanel.transform.parent);
		modePanel.name = "Mode Panel";
		modePanel.SetActive (false);
		Transform modeContent = modePanel.transform.Find ("Settings Scroll View/Viewport/Content");
		for (int i = modeContent.childCount - 1; i >= 0; i--) DestroyImmediate (modeContent.GetChild (i).gameObject);
		Rewire (modePanel.transform.Find ("Back Button").GetComponent<Button> (), MainMenuBtn);
		Image header = modePanel.transform.Find ("Settings Image").GetComponent<Image> ();
		Image playIcon = mainMenuBtns.transform.Find ("Start Game Button/Image").GetComponent<Image> ();
		header.sprite = playIcon.sprite;
		header.color = playIcon.color;

		MakeGoRow (toggleRow, modeContent, "ARCADE", -15f, StartArcade);
		MakeGoRow (toggleRow, modeContent, "PRACTICE", -150f, StartPractice);
		MoveRow (colourRow, modeContent, -285f);
		MoveRow (speedRow, modeContent, -420f);
		SetHeight (modeContent, 570f);
		Rewire (colourRow.Find ("Increase Button").GetComponent<Button> (), () => ColourValueChangeBtn (1));
		Rewire (colourRow.Find ("Decrease Button").GetComponent<Button> (), () => ColourValueChangeBtn (-1));
		Rewire (speedRow.Find ("Increase Button").GetComponent<Button> (), () => SpeedValueChangeBtn (1));
		Rewire (speedRow.Find ("Decrease Button").GetComponent<Button> (), () => SpeedValueChangeBtn (-1));

		// Settings keeps the remaining rows, shifted up into the gap.
		foreach (Transform row in settingsContent) {
			RectTransform rt = (RectTransform)row;
			rt.anchoredPosition += new Vector2 (0, 270f);
		}
		SetHeight (settingsContent, 580f);

		Rewire (mainMenuBtns.transform.Find ("Start Game Button").GetComponent<Button> (), OpenModePanel);
	}

	void MakeGoRow (Transform template, Transform parent, string label, float y, UnityEngine.Events.UnityAction action) {
		Transform row = Instantiate (template.gameObject, parent).transform;
		row.name = label + " Row";
		((RectTransform)row).anchoredPosition = new Vector2 (((RectTransform)template).anchoredPosition.x, y);
		foreach (Transform child in row) {
			Button b = child.GetComponent<Button> ();
			if (b != null) {
				Rewire (b, action);
				Text t = child.GetComponentInChildren<Text> (true);
				if (t != null) t.text = "GO";
			} else {
				Text t = child.GetComponent<Text> ();
				if (t != null) t.text = label;
			}
		}
	}

	static void MoveRow (Transform row, Transform parent, float y) {
		row.SetParent (parent, false);
		RectTransform rt = (RectTransform)row;
		rt.anchoredPosition = new Vector2 (rt.anchoredPosition.x, y);
	}

	static void SetHeight (Transform content, float h) {
		RectTransform rt = (RectTransform)content;
		rt.sizeDelta = new Vector2 (rt.sizeDelta.x, h);
	}

	// Icon style shared with the specials; the main buttons in one still column under a plain white title.
	void SkinMenu () {
		UiSkin.Apply (mainMenuBtns.transform.root);
		UiSkin.Header (settingsPanel.transform.Find ("Settings Image").GetComponent<Image> (), "settings");
		UiSkin.Header (modePanel.transform.Find ("Settings Image").GetComponent<Image> (), "play");
		Transform hs = highscorePanel.transform.Find ("Highscore Image");
		if (hs != null) UiSkin.Header (hs.GetComponent<Image> (), "leaderboard");

		foreach (GameObject panel in new[] { settingsPanel, modePanel, highscorePanel }) {
			Transform back = panel.transform.Find ("Back Button");
			if (back != null) UiSkin.InsetLeft ((RectTransform)back, 14f);
		}

		string[] column = { "Start Game Button", "HighScore Button", "Settings Button", "Exit Button" };
		const float size = 110f, step = 135f, top = 120f;
		for (int i = 0; i < column.Length; i++) {
			RectTransform rt = (RectTransform)mainMenuBtns.transform.Find (column [i]);
			UiSkin.Still (rt.gameObject);
			rt.sizeDelta = new Vector2 (size, size);
			rt.anchoredPosition = new Vector2 (0, top - i * step);
		}
		Transform title = mainMenuBtns.transform.Find ("Game Name Text");
		UiSkin.Still (title.gameObject);
		Text titleText = title.GetComponent<Text> ();
		titleText.color = Color.white;
		titleText.text = "QUB3D";
	}

	// ARCADE / PRACTICE tabs under the highscore list, cloned from a list entry.
	void BuildHighscoreTabs () {
		Text template = highScoreTxt [Leaderboard.Size - 1];
		arcadeTab = MakeTab (template, "ARCADE", -105f, false);
		practiceTab = MakeTab (template, "PRACTICE", 105f, true);
	}

	Text MakeTab (Text template, string label, float x, bool practice) {
		GameObject go = Instantiate (template.gameObject, template.transform.parent);
		go.name = label + " Tab";
		RectTransform rt = (RectTransform)go.transform;
		RectTransform trt = (RectTransform)template.transform;
		rt.sizeDelta = new Vector2 (200f, trt.sizeDelta.y);
		rt.anchoredPosition = new Vector2 (x, trt.anchoredPosition.y - 80f);
		Text t = go.GetComponent<Text> ();
		t.text = label;
		t.alignment = TextAnchor.MiddleCenter;
		t.fontSize = Mathf.RoundToInt (template.fontSize * 0.8f);
		t.resizeTextForBestFit = false;
		t.raycastTarget = true;
		Button b = go.AddComponent<Button> ();
		b.targetGraphic = t;
		b.transition = Selectable.Transition.None;
		b.onClick.AddListener (() => { GameAudio.Click (); showingPracticeBoard = practice; HighScoreDisplay (); });
		return t;
	}

}
